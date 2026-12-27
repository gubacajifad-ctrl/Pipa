use regex::Regex;
use std::sync::LazyLock;

// Lazy compilation keeps the date grammar out of the idle startup path.
fn pattern(s: &str) -> Regex {
    Regex::new(s).expect("static Portuguese grammar")
}
pub(crate) static REQUEST: LazyLock<Regex> = LazyLock::new(|| {
    pattern(
        r"(?i)^(?:oi[, ]+)?(?:pipa[, ]+)?(?:por favor[, ]+)?(?:(?:você )?(?:pode|poderia|consegue) |quero que (?:você )?)?(?:me (?:lembrar|lembre|lembra|avise|avisa)|lembre-me|lembra de|(?:crie|cria|criar|adicione|adicionar|coloque|agende|agendar) (?:um |uma )?(?:tarefa|lembrete))\b[\s,:-]*(?:(?:de|para|pra) )?",
    )
});
static UNCLEAR: LazyLock<Regex> = LazyLock::new(|| {
    pattern(
        r"(?i)\b(?:lembre|lembrar|lembra|avise|avisa|tarefa|agende|lembrete)\b.{0,200}\b(?:às?|as|pelas?)\s+(?:\d{1,2}|\p{L}+)(?: horas?)?\s+(?:em (?:beia|meia)|e beia)\b",
    )
});
static UNSUPPORTED: LazyLock<Regex> = LazyLock::new(|| {
    pattern(
        r"(?i)\b(semana|semanal|mensal|segundas?|terças?|quartas?|quintas?|sextas?|sábados?|domingos?|úteis|depois de amanhã|dia \d+|todo mês|fim de semana)\b|\d/\d",
    )
});
static DAILY: LazyLock<Regex> =
    LazyLock::new(|| pattern(r"(?i)\b(todos os dias|todo dia|diariamente)\b"));
static DAY: LazyLock<Regex> = LazyLock::new(|| pattern(r"(?i)\b(amanhã|hoje)\b"));
static RELATIVE: LazyLock<Regex> = LazyLock::new(|| {
    pattern(r"(?i)\bdaqui a (\d{1,3}|dez|quinze|vinte|uma|duas|cinco) (minutos?|horas?)\b")
});
static CLOCK: LazyLock<Regex> = LazyLock::new(|| {
    pattern(
        r"(?i)\b(?:às?|as|pelas?)\s+(\d{1,2}|uma|duas|três|quatro|cinco|seis|sete|oito|nove|dez|onze|doze|treze|quatorze|quinze|dezesseis|dezessete|dezoito|dezenove|vinte(?: e (?:uma|duas|três))?)(?:(?:[:h](\d{2}))|h| horas?)?(?: e (meia|quinze|trinta|\d{1,2})(?: minutos?)?)?(?: (?:da|à) (manhã|tarde|noite))?\b",
    )
});
static SPACE: LazyLock<Regex> = LazyLock::new(|| pattern(r"\s+"));
static FILLER: LazyLock<Regex> =
    LazyLock::new(|| pattern(r"(?i)^(?:(?:de|para|pra) )+|(?:,? por favor)$"));
static REMAINDER: LazyLock<Regex> = LazyLock::new(|| {
    pattern(r"(?i)\b(às|amanhã|hoje|daqui|diariamente|todos os dias|horas|meia|a cada)\b|\d:\d")
});
static BRIEF: LazyLock<Regex> = LazyLock::new(|| {
    pattern(
        r"^(?:pipa[, ]+)?(?:(?:me |faca |mostre |quero |diga |de |o |um )+)?(?:resumo (?:do meu dia|de hoje|do dia)|o que tenho (?:para )?hoje|como esta minha agenda hoje)[?!. ]*$",
    )
});
fn number(value: &str) -> Option<i32> {
    let value = value.to_lowercase();
    value.parse().ok().or_else(|| {
        [
            "zero",
            "uma",
            "duas",
            "três",
            "quatro",
            "cinco",
            "seis",
            "sete",
            "oito",
            "nove",
            "dez",
            "onze",
            "doze",
            "treze",
            "quatorze",
            "quinze",
            "dezesseis",
            "dezessete",
            "dezoito",
            "dezenove",
            "vinte",
            "vinte e uma",
            "vinte e duas",
            "vinte e três",
        ]
        .iter()
        .position(|&name| name == value)
        .map(|i| i as i32)
    })
}
#[derive(Debug, PartialEq)]
struct Task {
    title: String,
    days: i32,
    minute: i32,
    daily: bool,
}

fn parse(raw: &str, now: i32) -> Option<Task> {
    let tail = &raw[REQUEST.find(raw)?.end()..];
    let trim = [' ', ',', '.', '!', '?'];
    let input = tail.trim_matches(trim);
    if input.encode_utf16().count() > 300 || UNSUPPORTED.is_match(input) {
        return None;
    }
    let daily = DAILY.is_match(input);
    let input = DAILY.replace(input, "");
    let day = DAY.find(&input);
    let mut days = i32::from(day.is_some_and(|d| d.as_str().to_lowercase() == "amanhã"));
    let input = DAY.replace(&input, "");
    let (minute, span) = if let Some(parts) = RELATIVE.captures(&input) {
        if daily || day.is_some() {
            return None;
        }
        let amount = number(&parts[1])?;
        if amount <= 0 {
            return None;
        }
        let target = now
            + amount
                * if parts[2].starts_with(['h', 'H']) {
                    60
                } else {
                    1
                };
        days = target / 1440;
        (target % 1440, parts.get(0)?.range())
    } else {
        let parts = CLOCK.captures(&input)?;
        let mut hour = number(&parts[1])?;
        if parts.get(2).is_some() && parts.get(3).is_some() {
            return None;
        }
        let minutes = match parts.get(2).or_else(|| parts.get(3)) {
            None => 0,
            Some(m) => match m.as_str().to_lowercase().as_str() {
                "meia" | "trinta" => 30,
                v => number(v)?,
            },
        };
        if hour > 23 || minutes > 59 {
            return None;
        }
        if let Some(period) = parts.get(4) {
            match period.as_str().to_lowercase().as_str() {
                "tarde" | "noite" if hour < 12 => hour += 12,
                "manhã" if hour == 12 => hour = 0,
                _ => {}
            }
        }
        let target = hour * 60 + minutes;
        if day.is_none() && target < now {
            days = 1
        }
        (target, parts.get(0)?.range())
    };
    let mut title = input.into_owned();
    title.replace_range(span, "");
    let normalized = SPACE.replace_all(&title, " ");
    let cleaned = FILLER.replace_all(normalized.trim_matches(trim), "");
    let text = cleaned.trim();
    if !(2..=240).contains(&text.encode_utf16().count()) || REMAINDER.is_match(text) {
        return None;
    }
    let mut chars = text.chars();
    let title = chars.next()?.to_uppercase().chain(chars).collect();
    Some(Task {
        title,
        days,
        minute,
        daily,
    })
}

type Emit = extern "C" fn(*const u8, i32, i32, i32, i32);
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_spoken(
    op: i32,
    ptr: *const u16,
    len: i32,
    now: i32,
    emit: Option<Emit>,
) -> i32 {
    if ptr.is_null() || len < 0 || !(0..1440).contains(&now) {
        return 0;
    }
    let input = String::from_utf16_lossy(unsafe { std::slice::from_raw_parts(ptr, len as usize) });
    match op {
        0 => REQUEST.is_match(&input) as i32,
        1 => UNCLEAR.is_match(&input) as i32,
        2 => {
            if let (Some(task), Some(send)) = (parse(&input, now), emit) {
                send(
                    task.title.as_ptr(),
                    task.title.len() as i32,
                    task.days,
                    task.minute,
                    task.daily as i32,
                );
                1
            } else {
                0
            }
        }
        3 => BRIEF.is_match(&input) as i32,
        _ => 0,
    }
}
#[test]
fn speech() {
    let task = parse("Me avise daqui a 20 minutos para desligar o forno", 1430).unwrap();
    assert_eq!(
        (task.days, task.minute, task.title.as_str()),
        (1, 10, "Desligar o forno")
    );
    let daily = parse(
        "Pipa, me lembre de tomar água todos os dias às oito da manhã.",
        870,
    )
    .unwrap();
    assert_eq!((daily.daily, daily.days, daily.minute), (true, 1, 480));
    assert!(parse("Me lembre de estudar às 25:00", 0).is_none());
    assert!(parse("Me avise dia 15 às 8 para sair", 0).is_none());
    assert!(UNCLEAR.is_match("Oi, me lembre amanhã às oito em beia da manhã"));
    assert!(BRIEF.is_match("pipa, resumo do meu dia"));
}
fn summary(items: &[serde_json::Value], day: &str, hour: i32) -> String {
    let mut today = Vec::new();
    let (mut overdue, mut loose) = (0, 0);
    for item in items {
        if item["finished"] == true {
            continue;
        }
        let date = item["date"].as_str().unwrap_or_default();
        if date.is_empty() {
            loose += 1;
            continue;
        }
        if date > day {
            continue;
        }
        if date < day && item["daily"] != true {
            overdue += 1;
            continue;
        }
        today.push((
            item["time"].as_str().unwrap_or_default(),
            item["title"].as_str().unwrap_or_default(),
        ));
    }
    today.sort_by_key(|&(time, _)| (time.is_empty(), time));
    let greeting = match hour {
        0..12 => "Bom dia",
        12..18 => "Boa tarde",
        _ => "Boa noite",
    };
    let count = today.len();
    let suffix = if count == 1 {
        "tarefa pendente"
    } else {
        "tarefas pendentes"
    };
    let mut result = format!("{greeting}! Hoje você tem {count} {suffix}.");
    if overdue > 0 {
        result.push_str(&format!(" Em atraso de outros dias: {overdue}."))
    }
    if loose > 0 {
        result.push_str(&format!(" Sem data: {loose}."))
    }
    for (time, title) in today.iter().take(4) {
        result.push_str("\n• ");
        if !time.is_empty() {
            result.push_str(time);
            result.push_str("  ")
        }
        result.push_str(title);
    }
    if count > 4 {
        result.push_str("\nVeja as demais em Minhas tarefas.")
    }
    result
}
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_brief(ptr: *const u8, len: i32, emit: extern "C" fn(*const u8, i32)) {
    if ptr.is_null() || len <= 0 {
        return;
    }
    let Ok(data) = serde_json::from_slice::<serde_json::Value>(unsafe {
        std::slice::from_raw_parts(ptr, len as usize)
    }) else {
        return;
    };
    if let (Some(items), Some(day), Some(hour)) = (
        data["items"].as_array(),
        data["day"].as_str(),
        data["hour"].as_i64(),
    ) {
        let text = summary(items, day, hour as i32);
        emit(text.as_ptr(), text.len() as i32)
    }
}
