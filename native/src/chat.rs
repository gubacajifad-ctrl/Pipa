pub(crate) fn quick(input: &str) -> bool {
    if input.encode_utf16().count() > 180 {
        return false;
    }
    let q = input.to_lowercase();
    [
        "o que é",
        "o que significa",
        "quem foi",
        "quem é",
        "qual a capital",
        "qual é a capital",
        "como se escreve",
        "como se diz",
        "quanto é",
        "quanto dá",
        "qual a diferença entre",
    ]
    .iter()
    .any(|prefix| {
        q.strip_prefix(prefix)
            .is_some_and(|tail| tail.starts_with(char::is_whitespace))
    }) && !q
        .split(|c: char| !c.is_alphanumeric() && c != '_')
        .any(|word| {
            matches!(
                word,
                "tela"
                    | "arquivo"
                    | "janela"
                    | "pesquise"
                    | "abra"
                    | "clique"
                    | "navegue"
                    | "site"
                    | "internet"
                    | "hoje"
            )
        })
}

fn number(text: &str) -> Option<(i64, &str)> {
    let digits = text.strip_prefix('-').unwrap_or(text);
    let n = digits.bytes().take_while(u8::is_ascii_digit).count();
    if !(1..=9).contains(&n) {
        return None;
    }
    let (num, rest) = text.split_at(text.len() - digits.len() + n);
    Some((num.parse().ok()?, rest.trim_start()))
}
fn calculate(q: &str) -> Option<String> {
    let expression = [
        "quanto é ",
        "quanto e ",
        "quanto dá ",
        "quanto da ",
        "quanto são ",
        "calcule ",
    ]
    .into_iter()
    .find_map(|p| q.strip_prefix(p))
    .unwrap_or(q);
    let (a, rest) = number(expression)?;
    let (op, rhs) = [
        "mais",
        "menos",
        "vezes",
        "dividido por",
        "% de",
        "por cento de",
        "+",
        "*",
        "/",
        "x",
        "×",
        "÷",
        "-",
    ]
    .into_iter()
    .find_map(|op| rest.strip_prefix(op).map(|rhs| (op, rhs.trim())))?;
    let (b, end) = number(rhs)?;
    if !end.is_empty() {
        return None;
    }
    Some(match op {
        "mais" | "+" => (a + b).to_string(),
        "menos" | "-" => (a - b).to_string(),
        "vezes" | "*" | "x" | "×" => (a * b).to_string(),
        "% de" | "por cento de" => decimal(a * b, 100),
        _ if b == 0 => "Não dá para dividir por zero.".into(),
        _ => decimal(a, b),
    })
}
// Match decimal precision and round ties to even without a floating-point conversion.
fn decimal(a: i64, b: i64) -> String {
    let divisor = b.unsigned_abs() as u128;
    let mut n = a.unsigned_abs() as u128;
    let mut remainder = n % divisor;
    n /= divisor;
    let mut scale = 0;
    let max = (1u128 << 96) - 1;
    while scale < 28 && remainder != 0 {
        let next = n * 10 + remainder * 10 / divisor;
        if next > max {
            break;
        }
        n = next;
        remainder = remainder * 10 % divisor;
        scale += 1;
    }
    if remainder * 2 > divisor || remainder * 2 == divisor && n % 2 == 1 {
        n += 1
    }
    let mut value = format!("{n:0width$}", width = scale + 1);
    if scale > 0 {
        value.insert(value.len() - scale, ',');
    }
    if n != 0 && (a < 0) != (b < 0) {
        value.insert(0, '-')
    }
    value
}
fn instant(input: &str) -> Option<String> {
    if input.encode_utf16().count() > 100 {
        return None;
    }
    let normalized = input
        .to_lowercase()
        .split(|c: char| c.is_whitespace() || ",!?.".contains(c))
        .filter(|p| !p.is_empty())
        .collect::<Vec<_>>()
        .join(" ");
    let q = normalized.strip_prefix("pipa ").unwrap_or(&normalized);
    let q = q.strip_suffix(" pipa").unwrap_or(q);
    Some(
        match q {
            "oii" | "olá pipa" | "e aí" | "opa" | "oi" | "olá" | "ola" | "oi pipa" => {
                "Oi! Como posso ajudar?"
            }
            "tudo bem"
            | "oi tudo bem"
            | "como você está"
            | "olá tudo bem"
            | "como vai"
            | "como você está se sentindo" => "Estou ótima! E você, como está?",
            "obrigado" | "obrigada" | "valeu" => "Por nada!",
            "bom dia" => "Bom dia! Como posso ajudar?",
            "boa tarde" => "Boa tarde! Como posso ajudar?",
            "boa noite" => "Boa noite! Como posso ajudar?",
            "que horas sao"
            | "que horas são agora aqui"
            | "qual o horário"
            | "que horas são"
            | "que horas são agora"
            | "qual é a hora" => "@time",
            "que dia e hoje"
            | "qual a data de hoje"
            | "que dia da semana é hoje"
            | "que dia é hoje"
            | "qual é a data de hoje" => "@date",
            _ => return calculate(q),
        }
        .into(),
    )
}
type Sink = extern "C" fn(*const u8, i32);
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_chat(op: i32, input: *const u16, len: i32, sink: Sink) -> i32 {
    if input.is_null() || !(0..=180).contains(&len) {
        return 0;
    }
    let query =
        String::from_utf16_lossy(unsafe { std::slice::from_raw_parts(input, len as usize) });
    if op == 1 {
        return quick(&query) as i32;
    }
    if let Some(reply) = instant(&query) {
        sink(reply.as_ptr(), reply.len() as i32);
        return 1;
    }
    0
}
#[test]
fn shortcuts() {
    for (input, expected) in [
        ("Pipa, bom dia!", "Bom dia! Como posso ajudar?"),
        ("Quanto é 12 × 8?", "96"),
        ("-2--3", "1"),
        ("25 por cento de 22", "5,5"),
        ("1 / 3", "0,3333333333333333333333333333"),
        ("10 dividido por 0", "Não dá para dividir por zero."),
    ] {
        assert_eq!(instant(input).as_deref(), Some(expected))
    }
    assert!(instant("1234567890 x 10").is_none());
    assert!(quick("Qual é a capital da Índia?"));
    assert!(!quick("O que é esse arquivo?"));
}
