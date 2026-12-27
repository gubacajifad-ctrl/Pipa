use regex::Regex;
use serde_json::{Value, json};
use std::sync::LazyLock;

static TASK: LazyLock<Regex> = LazyLock::new(|| {
    Regex::new(r"(?i)\b(tarefas?|pendências?|lembrete|lembre|anote|agende|conclua|finalize|organize|planeje|planejar|plano|divida|etapas|checklist|adicione|inclua)\b").unwrap()
});

pub(crate) fn text(v: &Value) -> &str {
    v.as_str().unwrap_or_default()
}
fn intent(q: &str) -> bool {
    crate::spoken::REQUEST.is_match(q) || TASK.is_match(q)
}
fn preference(c: &Value) -> String {
    if c["adapt"] != true {
        return "Adaptação desativada.".into();
    }
    let detail = match c["detailScore"].as_i64().unwrap_or_default() {
        ..0 => "Prefere respostas breves.",
        0 => "Detalhamento automático.",
        _ => "Prefere explicações detalhadas.",
    };
    let examples = match c["exampleScore"].as_i64().unwrap_or_default() {
        ..0 => "Prefere evitar exemplos.",
        0 => "Exemplos quando úteis.",
        _ => "Gosta de exemplos.",
    };
    format!("{detail} {examples}")
}
fn personality(c: &Value) -> String {
    let mut tone = text(&c["style"]);
    if tone.trim().is_empty() || tone == "Responda em português, com simpatia e brevidade." {
        tone = "Fale em português com carinho e atenção de mãe, sem infantilizar, julgar ou presumir gênero. Evite apelidos, saudações repetitivas e despedidas automáticas. Respeite a autonomia, escute antes de aconselhar e ofereça ajuda prática quando útil.";
    }
    let pref = if c["adapt"] == true {
        preference(c)
    } else {
        String::new()
    };
    format!("{tone} {pref} Priorize o pedido atual.")
}
fn schedule(day: &str) -> String {
    format!(
        "Hoje é {day}. Para criar tarefas inclua date (yyyy-MM-dd), time (HH:mm), daily (booleano) e category quando solicitado. Use hoje como início de uma rotina sem data. "
    )
}
fn enabled(c: &Value) -> bool {
    c["mode"] == 2
        && (c["allowCreate"] == true || c["allowComplete"] == true)
        && intent(text(&c["input"]))
}
fn native(c: &Value) -> bool {
    c["nativeTools"] == true && enabled(c)
}
fn instructions(c: &Value) -> String {
    let mut s = format!(
        "Você é Pipa. {} Seja direta. Não afirme que executou uma ação. ",
        personality(c)
    );
    if c["useMemory"] == true {
        s.push_str("Preferências do usuário: ");
        s.push_str(text(&c["memory"]));
        s.push('\n')
    }
    if c["mode"] == 1 {
        return s
            + "Proponha um plano com etapas concretas e ordenadas em português. Não execute ações.";
    }
    if c["mode"] != 2 {
        return s + "Apenas converse. Não emita comandos.";
    }
    if !enabled(c) {
        return s;
    }
    s.push_str(&schedule(text(&c["day"])));
    if c["nativeTools"] == true {
        return s
            + "Para modificar tarefas use propose_tasks uma vez com até oito etapas, somente se solicitado. Para concluir, use o título exato informado pelo usuário.";
    }
    s.push_str(r#"Se houver pedido de organização ou de mudança de tarefas, proponha somente um JSON no formato {"actions":[{"action":"create","title":"título curto"}]}. Até 8 etapas. "#);
    s.push_str(if c["allowCreate"] == true {
        "Use create para novas tarefas. "
    } else {
        "Não crie tarefas. "
    });
    s.push_str(if c["allowComplete"] == true {
        "Use complete apenas quando solicitado, com o título exato informado pelo usuário. "
    } else {
        "Não conclua tarefas. "
    });
    s + "Para outras perguntas responda normalmente."
}
fn tool(c: &Value) -> Value {
    if !native(c) {
        return Value::Null;
    }
    let mut allowed = Vec::with_capacity(2);
    if c["allowCreate"] == true {
        allowed.push("create")
    }
    if c["allowComplete"] == true {
        allowed.push("complete")
    }
    let step = json!({"type":"object","additionalProperties":false,"required":["action","title"],"properties":{
    "action":{"type":"string","enum":allowed},"title":{"type":"string","maxLength":240},"date":{"type":"string"},"time":{"type":"string"},"daily":{"type":"boolean"},"category":{"type":"string"}
    }});
    json!({"type":"function","function":{"name":"propose_tasks","description":"Propor alterações na lista local para revisão do usuário.","parameters":{
    "type":"object","additionalProperties":false,"required":["actions"],"properties":{"actions":{"type":"array","minItems":1,"maxItems":8,"items":step}}
    }}})
}
fn response(c: &Value) -> Result<Value, &'static str> {
    let msg = &c["message"];
    if !msg["tool_calls"].is_null() {
        let err = "Envie somente um plano por vez.";
        match msg["tool_calls"].as_array().ok_or(err)?.as_slice() {
            [] => {}
            [call] => {
                if c["native"] != true {
                    return Err("Ferramentas não habilitadas.");
                }
                let f = &call["function"];
                if call["type"] != "function" || f["name"] != "propose_tasks" {
                    return Err("Ferramenta não permitida.");
                }
                if !text(&f["arguments"]).trim_start().starts_with('{') {
                    return Err("A proposta não contém um plano válido.");
                }
                return Ok(f["arguments"].clone());
            }
            _ => return Err(err),
        }
    }
    Ok(msg["content"].as_str().into())
}
fn route(c: &Value) -> Value {
    let q = text(&c["input"]);
    let plain = c["mode"] != 1 && !intent(q);
    let available = |id: &Value| {
        !text(id).is_empty() && c["models"].as_array().is_some_and(|list| list.contains(id))
    };
    let light = &c["lightModel"];
    let model = if plain && available(light) && crate::chat::quick(q) {
        light
    } else {
        &c["model"]
    };
    let reserve = &c["reserveModel"];
    let fallback = if plain && model != reserve && available(reserve) {
        text(reserve)
    } else {
        ""
    };
    json!({"model":model,"fallback":fallback,"fast":plain&&c["mode"]==2&&q.encode_utf16().count()<=180})
}
fn dispatch(op: i32, data: Value) -> Result<Value, String> {
    use crate::tasks;
    let c = &data;
    Ok(match op {
        0 => intent(text(c)).into(),
        1 => preference(c).into(),
        2 => personality(c).into(),
        3 => instructions(c).into(),
        4 => schedule(text(c)).into(),
        5 => native(c).into(),
        6 => tool(c),
        7 => response(c)?,
        8 => route(c),
        9 => tasks::parse(text(c))?,
        10 | 11 => return tasks::change(data, op == 11),
        12 => tasks::normalize(c["op"].clone(), text(&c["day"]))?,
        13 => tasks::time_ok(text(c)).into(),
        _ => return Err("Operação inválida.".into()),
    })
}
// The caller owns both the input and callback for this synchronous call.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_agent(
    op: i32,
    ptr: *const u8,
    len: i32,
    emit: extern "C" fn(*const u8, i32),
) -> i32 {
    if ptr.is_null() || !(1..=16777216).contains(&len) {
        return -1;
    }
    let Ok(data) = serde_json::from_slice(unsafe { std::slice::from_raw_parts(ptr, len as usize) })
    else {
        return -1;
    };
    match dispatch(op, data) {
        Ok(v) => {
            let s = v.to_string();
            emit(s.as_ptr(), s.len() as i32);
            1
        }
        Err(e) => {
            emit(e.as_ptr(), e.len() as i32);
            0
        }
    }
}
#[test]
fn task_permissions() {
    let mut c = json!({"mode":2,"nativeTools":true,"input":"crie uma tarefa","allowCreate":true,"memory":"private"});
    assert_eq!(
        tool(&c).pointer("/function/parameters/properties/actions/items/properties/action/enum"),
        Some(&json!(["create"]))
    );
    assert!(!instructions(&c).contains("private"));
    c["mode"] = 1.into();
    assert!(tool(&c).is_null());
    assert!(response(&json!({"message":{"tool_calls":[{}]}})).is_err());
    assert!(response(&json!({"native":true,"message":{"tool_calls":[{"type":"function","function":{"name":"other"}}]}})).is_err());
}
#[test]
fn fallback_scope() {
    let mut c = json!({"model":"a","reserveModel":"b","models":["a","b"],"input":"oi","mode":2});
    assert_eq!(route(&c)["fallback"], "b");
    c["input"] = "agende uma tarefa".into();
    assert_eq!(route(&c)["fallback"], "");
}
