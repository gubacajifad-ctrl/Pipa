use serde_json::{Value, json};

fn provider(input: &Value) -> Result<Value, &'static str> {
    if input["nvidia"] == true && input["host"] != "integrate.api.nvidia.com" {
        return Err("Selecione NVIDIA NIM para esta chave.");
    }
    let model = input["model"].as_str().unwrap_or_default();
    if model.trim().is_empty()
        || input["local"] != true && input["hasKey"] != true
        || input["remoteVoice"] == true && input["transcription"] != true
    {
        return Err("Preencha o modelo, a chave para IA remota e o modelo de voz se ativado.");
    }
    let parse = |key: &str| input[key].as_str()?.trim().parse::<u32>().ok();
    let seconds = parse("seconds").filter(|n| (2..=120).contains(n));
    let font = parse("font").filter(|n| (12..=24).contains(n));
    if seconds.is_none() || font.is_none() {
        return Err("Verifique a duração e o tamanho da letra.");
    }
    let mut models: Vec<_> = input["models"]
        .as_array()
        .into_iter()
        .flatten()
        .filter_map(Value::as_str)
        .collect();
    if !models.contains(&model) {
        models.insert(0, model)
    }
    let keep = |key: &str| {
        input[key]
            .as_str()
            .filter(|m| input["same"] == true && models.contains(m))
            .unwrap_or_default()
    };
    Ok(
        json!({"font":font,"seconds":seconds,"models":models,"lightModel":keep("lightModel"),"reserveModel":keep("reserveModel")}),
    )
}
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_settings(
    data: *const u8,
    n: i32,
    emit: extern "C" fn(*const u8, i32),
) -> i32 {
    if data.is_null() || !(1..=16777216).contains(&n) {
        return -1;
    }
    let Ok(input) = serde_json::from_slice(unsafe { std::slice::from_raw_parts(data, n as usize) })
    else {
        return -1;
    };
    match provider(&input) {
        Ok(value) => {
            let json = value.to_string();
            emit(json.as_ptr(), json.len() as i32);
            1
        }
        Err(msg) => {
            emit(msg.as_ptr(), msg.len() as i32);
            0
        }
    }
}
#[test]
fn validate() {
    let mut v = json!({"local":true,"model":"primary","seconds":"5","font":"15","models":["light"],"lightModel":"light","same":true});
    let p = provider(&v).unwrap();
    assert_eq!(p["models"], json!(["primary", "light"]));
    assert_eq!(p["lightModel"], "light");
    v["same"] = false.into();
    assert_eq!(provider(&v).unwrap()["lightModel"], "");
    v["font"] = "25".into();
    assert!(provider(&v).is_err());
    v["font"] = "15".into();
    v["local"] = false.into();
    assert!(provider(&v).is_err());
}

pub(crate) fn minute(s: &str) -> Option<i32> {
    let b = s.as_bytes();
    if b.len() != 5 || b[2] != b':' || ![b[0], b[1], b[3], b[4]].iter().all(u8::is_ascii_digit) {
        return None;
    }
    let h = s[..2].parse::<i32>().ok()?;
    let m = s[3..].parse::<i32>().ok()?;
    (h < 24 && m < 60).then_some(h * 60 + m)
}
fn quiet(from: &str, to: &str, now: i32) -> i32 {
    if from.is_empty() && to.is_empty() {
        return 0;
    }
    let (Some(a), Some(b)) = (minute(from), minute(to)) else {
        return -1;
    };
    if a == b {
        return -1;
    }
    i32::from(if a < b {
        (a..b).contains(&now)
    } else {
        now >= a || now < b
    })
}
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_quiet(a: *const u16, n: i32, b: *const u16, m: i32, now: i32) -> i32 {
    let read = |p: *const u16, len: i32| {
        if p.is_null() || !(0..=5).contains(&len) {
            return None;
        }
        String::from_utf16(unsafe { std::slice::from_raw_parts(p, len as usize) }).ok()
    };
    match (read(a, n), read(b, m)) {
        (Some(a), Some(b)) => quiet(&a, &b, now),
        _ => -1,
    }
}
#[test]
fn overnight() {
    assert_eq!(quiet("22:00", "06:00", 360), 0);
    assert_eq!(quiet("22:00", "06:00", 1320), 1);
    assert_eq!(quiet("00:00", "00:00", 23), -1);
    assert_eq!(quiet("24:00", "01:00", 0), -1);
}
