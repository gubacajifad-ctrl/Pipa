use super::agent::text;
use serde_json::{Value, json};
use std::collections::HashSet;

fn date_ok(date: &str) -> bool {
    if date.is_empty() {
        return true;
    }
    let b = date.as_bytes();
    if b.len() != 10
        || b[4] != b'-'
        || b[7] != b'-'
        || !b
            .iter()
            .enumerate()
            .all(|(i, x)| i == 4 || i == 7 || x.is_ascii_digit())
    {
        return false;
    }
    let y = date[..4].parse::<u32>().unwrap_or_default();
    let d = date[8..].parse::<u32>().unwrap_or_default();
    let max = match &date[5..7] {
        "02" if y % 400 == 0 || (y % 4 == 0 && y % 100 != 0) => 29,
        "02" => 28,
        "04" | "06" | "09" | "11" => 30,
        "01" | "03" | "05" | "07" | "08" | "10" | "12" => 31,
        _ => 0,
    };
    y > 0 && (1..=max).contains(&d)
}
pub(crate) fn time_ok(t: &str) -> bool {
    t.is_empty() || crate::settings::minute(t).is_some()
}
fn title(op: &Value) -> Result<&str, String> {
    let s = text(&op["title"]);
    if s.trim().is_empty()
        || s.encode_utf16().count() > 240
        || s.chars().any(|ch| {
            ch.is_control() || matches!(ch,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}')
        })
    {
        return Err("Título inválido.".into());
    }
    Ok(s.trim())
}
pub(crate) fn normalize(mut op: Value, day: &str) -> Result<Value, String> {
    let title = title(&op)?.to_owned();
    let time = text(&op["time"]).trim();
    let mut date = text(&op["date"]).trim();
    if date.is_empty() && (op["daily"] == true || !time.is_empty()) {
        date = day
    }
    if !date_ok(date) {
        return Err("Data inválida.".into());
    }
    if !time_ok(time) {
        return Err("Use um horário de 00:00 a 23:59.".into());
    }
    let mut category = text(&op["category"]).trim();
    if category.is_empty() {
        category = "Pessoal"
    }
    if category.encode_utf16().count() > 32 || category.chars().any(char::is_control) {
        return Err("Use até 32 caracteres na categoria.".into());
    }
    let (date, time, category) = (date.to_owned(), time.to_owned(), category.to_owned());
    op["date"] = date.into();
    op["time"] = time.into();
    op["category"] = category.into();
    op["title"] = title.into();
    Ok(op)
}
pub(crate) fn parse(raw: &str) -> Result<Value, String> {
    let err = "A proposta não contém um plano válido.";
    let mut s = raw.trim();
    if let Some(body) = s.strip_prefix("\x60\x60\x60") {
        s = body.trim_end_matches("\x60\x60\x60").trim();
        if s.get(..4).is_some_and(|p| p.eq_ignore_ascii_case("json")) {
            s = s[4..].trim()
        }
    }
    if s.encode_utf16().count() > 8000 {
        return Err("Plano muito longo. Peça até oito ações.".into());
    }
    let mut data: Value = serde_json::from_str(s).map_err(|_| err)?;
    if data.as_object().is_none_or(|obj| obj.len() != 1) || !data["actions"].is_array() {
        return Err(err.into());
    }
    for op in data["actions"].as_array().ok_or(err)? {
        if !op.is_object()
            || !op["action"].is_string()
            || !op["title"].is_string()
            || op
                .as_object()
                .is_some_and(|obj| obj.values().any(|v| v.is_array() || v.is_object()))
        {
            return Err(err.into());
        }
    }
    Ok(data["actions"].take())
}
pub(crate) fn change(mut c: Value, apply: bool) -> Result<Value, String> {
    let day = text(&c["day"]).to_owned();
    let mut plan = c["plan"].take();
    let ops = plan.as_array_mut().ok_or("Plano inválido.")?;
    if c["mode"] != 2 || !(1..=8).contains(&ops.len()) {
        return Err("A Pipa só executa de 1 a 8 ações no modo Agir.".into());
    }
    let mut list = c["items"].take();
    let items = list.as_array_mut().ok_or("Lista inválida.")?;
    let mut seen = HashSet::new();
    let mut created = 0;
    let mut lines = String::new();
    for op in ops.iter_mut() {
        let name = title(op)?.to_owned();
        let folded = name.to_uppercase();
        if !seen.insert(folded.clone()) {
            return Err("Há etapas repetidas. Reformule o pedido.".into());
        }
        let create = op["action"] == "create";
        if !(create && c["allowCreate"] == true
            || op["action"] == "complete" && c["allowComplete"] == true)
        {
            return Err("Ação não autorizada nas configurações.".into());
        }
        op["title"] = name.clone().into();
        if create {
            *op = normalize(op.take(), &day)?
        }
        let mut matches = items.iter_mut().filter(|i| {
            let pending = if i["daily"] == true {
                (create || text(&i["date"]) <= day.as_str())
                    && !i["completed"]
                        .as_array()
                        .is_some_and(|days| days.iter().any(|d| d == &day))
            } else {
                i["done"] != true
            };
            pending && text(&i["title"]).to_uppercase() == folded
        });
        if create {
            if matches.next().is_some() {
                return Err(format!("Tarefa já pendente: {name}"));
            }
            if apply {
                let mut item = op.clone();
                if let Some(fields) = item.as_object_mut() {
                    fields.remove("action");
                }
                items.push(item);
                created += 1;
            }
        } else {
            let err = || format!("Informe o título exato de uma única tarefa pendente: {name}");
            let item = matches.next().ok_or_else(err)?;
            if matches.next().is_some() {
                return Err(err());
            }
            if apply {
                if item["daily"] == true {
                    item["completed"]
                        .as_array_mut()
                        .ok_or("Histórico inválido.")?
                        .push(day.clone().into())
                } else {
                    item["done"] = true.into()
                }
            }
        }
        if apply {
            lines.push_str("\n✓ ");
            lines.push_str(&name);
            if !text(&op["date"]).is_empty() {
                lines.push_str(&format!(" · {} {}", text(&op["date"]), text(&op["time"])))
            }
            if op["daily"] == true {
                lines.push_str(" · diariamente")
            }
        }
    }
    if !apply {
        return Ok(plan);
    }
    let report = format!(
        "Criadas: {created}   ·   Concluídas: {}",
        ops.len() - created
    );
    Ok(json!({"report":report,"lines":lines,"items":items}))
}
#[test]
fn changes() {
    assert!(date_ok("2024-02-29"));
    assert!(!date_ok("2025-02-29"));
    assert!(!time_ok("25:10"));
    let mut c = json!({"day":"2026-01-02","mode":2,"items":[],"allowCreate":true,"plan":[{"action":"create","title":"Ler","time":"08:00"}]});
    assert_eq!(
        change(c.clone(), true).unwrap()["items"][0]["date"],
        "2026-01-02"
    );
    for mode in [0, 1] {
        c["mode"] = mode.into();
        assert!(change(c.clone(), true).is_err())
    }
    c["mode"] = 2.into();
    c["allowCreate"] = false.into();
    assert!(change(c, true).is_err());
}
