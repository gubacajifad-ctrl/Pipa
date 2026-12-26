use serde_json::Value;
use std::collections::HashSet;

// The adapter normalizes accents once before passing a batch. Original message bodies stay in the UI.
fn terms(value: &str) -> HashSet<&str> {
    value
        .split(|c: char| !c.is_alphanumeric())
        .filter(|s| {
            s.chars().take(3).count() == 3
                && !matches!(
                    *s,
                    "como"
                        | "para"
                        | "quero"
                        | "uma"
                        | "meu"
                        | "minha"
                        | "meus"
                        | "minhas"
                        | "seus"
                        | "suas"
                        | "que"
                        | "sobre"
                        | "com"
                        | "por"
                        | "dos"
                        | "das"
                        | "essa"
                        | "esse"
                        | "isso"
                        | "esta"
                        | "este"
                        | "sao"
                        | "voce"
                        | "pipa"
                        | "qual"
                        | "mais"
                        | "favor"
                        | "pode"
                        | "fazer"
                        | "tem"
                        | "sem"
                        | "nos"
                        | "nao"
                )
        })
        .collect()
}
fn select(data: &Value) -> Option<Vec<(usize, usize)>> {
    let query = terms(data["query"].as_str()?);
    let rows = data["rows"].as_array()?;
    let mut result = Vec::new();
    if data["notes"] == true {
        let mut ranked = Vec::new();
        for (index, item) in rows.iter().enumerate() {
            let topic = item["topic"].as_str()?;
            let score = 4 * terms(topic).intersection(&query).count()
                + terms(item["detail"].as_str()?).intersection(&query).count();
            if score > 0 {
                ranked.push((index, topic, score, item["scoped"] == true))
            }
        }
        ranked.sort_by_key(|r| std::cmp::Reverse((r.2, r.3)));
        let mut seen = HashSet::new();
        for (index, topic, ..) in ranked {
            if seen.insert(topic) {
                result.push((index, 0))
            }
            if result.len() == 3 {
                break;
            }
        }
    } else {
        let mut remaining = 8000;
        for (index, row) in rows.iter().enumerate().rev() {
            if remaining == 0 {
                break;
            }
            if index + 6 < rows.len() && terms(row["matchText"].as_str()?).is_disjoint(&query) {
                continue;
            }
            let mut count = (row["length"].as_u64()? as usize).min(2400).min(remaining);
            if row["endsHigh"] == true && count == 2400 {
                count -= 1
            }
            result.push((index, count));
            remaining -= count;
        }
        result.reverse();
    }
    Some(result)
}
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_recall(ptr: *const u8, n: i32, emit: extern "C" fn(i32, i32)) -> i32 {
    if ptr.is_null() || n <= 0 {
        return 0;
    }
    let Ok(data) = serde_json::from_slice(unsafe { std::slice::from_raw_parts(ptr, n as usize) })
    else {
        return 0;
    };
    let Some(rows) = select(&data) else { return 0 };
    for (index, count) in rows {
        emit(index as i32, count as i32)
    }
    1
}
#[test]
fn recall() {
    let notes = serde_json::json!({"query":"cafe","notes":true,"rows":[{"topic":"cafe","detail":"teste"},{"topic":"cafe","detail":"teste","scoped":true},{"topic":"pipa","detail":"cafe"}]});
    assert_eq!(select(&notes).unwrap(), [(1, 0), (2, 0)]);
    let chat = serde_json::json!({"query":"oi","rows":vec![serde_json::json!({"length":4500});6]});
    assert_eq!(
        select(&chat).unwrap(),
        [(2, 800), (3, 2400), (4, 2400), (5, 2400)]
    );
}
