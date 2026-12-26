use scraper::{ElementRef, Html, Selector};
use std::collections::HashSet;

fn visible(el: ElementRef<'_>) -> bool {
    std::iter::once(el)
        .chain(el.ancestors().filter_map(ElementRef::wrap))
        .enumerate()
        .all(|(depth, e)| {
            depth < 100
                && !matches!(
                    e.value().name(),
                    "style" | "script" | "template" | "svg" | "noscript"
                )
                && e.attr("hidden").is_none()
        })
}
fn text(el: ElementRef<'_>, limit: usize) -> String {
    let mut result = String::new();
    let mut remaining = limit;
    for node in el.descendants() {
        if let Some(s) = node.value().as_text()
            && node
                .parent()
                .and_then(ElementRef::wrap)
                .is_some_and(visible)
        {
            for word in s.split_whitespace() {
                if !result.is_empty() {
                    result.push(' ');
                    remaining -= 1;
                }
                for c in word.chars().take(remaining) {
                    result.push(c);
                    remaining -= 1;
                }
                if remaining == 0 {
                    return result;
                }
            }
        }
    }
    result
}
fn select(css: &str) -> Selector {
    Selector::parse(css).expect("static selector")
}
fn parse(html: &str, search: bool) -> Vec<u8> {
    let doc = Html::parse_document(html);
    let root = doc
        .select(&select("#b_results"))
        .next()
        .unwrap_or_else(|| doc.root_element());
    let mut body = String::new();
    if !search {
        let mut seen = HashSet::new();
        let rows = select("tr");
        let tables = root
            .select(&select("table.infobox,table.wikitable"))
            .take(2)
            .flat_map(|t| {
                let v: Vec<_> = t.select(&rows).collect();
                let skip = v.len().saturating_sub(8);
                v.into_iter().skip(skip)
            })
            .collect::<Vec<_>>();
        for el in tables.into_iter().chain(
            root.select(&select("h1,h2,h3,h4,h5,p,li,blockquote,pre"))
                .take(300),
        ) {
            let s = text(el, 24000);
            if s.is_empty() || seen.contains(&s) {
                continue;
            }
            if !body.is_empty() {
                body.push_str("\n\n")
            }
            body.push_str(&s);
            seen.insert(s);
            if body.len() >= 24000 {
                break;
            }
        }
        if body.chars().count() < 60 {
            body = text(root, 24000)
        }
    }
    let heading = select("h3");
    let row = select(".b_algo,.result,.g");
    let desc = select("p,.result__snippet,.VwiC3b");
    let mut links = Vec::new();
    for a in root.select(&select("a[href]")).filter(|a| visible(*a)) {
        let href = a.attr("href").unwrap_or_default();
        if href.is_empty() || href.starts_with('#') || href.len() > 1500 {
            continue;
        }
        let mut label = a;
        let mut snippet = String::new();
        if search {
            if let Some(h) = a.select(&heading).next() {
                label = h
            } else if !a.value().classes().any(|c| c == "result__a")
                && !a
                    .parent()
                    .and_then(ElementRef::wrap)
                    .is_some_and(|p| p.value().name() == "h2")
            {
                continue;
            }
            if let Some(d) = a
                .ancestors()
                .filter_map(ElementRef::wrap)
                .find(|p| row.matches(p))
                .and_then(|p| p.select(&desc).next())
            {
                snippet = text(d, 320)
            }
        }
        let title = text(label, if search { 130 } else { 90 });
        if !title.is_empty() {
            links.push((href, title, snippet))
        }
        if links.len() == 250 {
            break;
        }
    }
    serde_json::to_vec(
        &serde_json::json!({"Text":body.chars().take(24000).collect::<String>(),"Links":links}),
    )
    .unwrap_or_default()
}
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_html(
    data: *const u16,
    len: i32,
    search: i32,
    sink: extern "C" fn(*const u8, i32),
) {
    if data.is_null() || !(0..=16_777_216).contains(&len) {
        return;
    }
    let html = String::from_utf16_lossy(unsafe { std::slice::from_raw_parts(data, len as usize) });
    let result = parse(&html, search != 0);
    sink(result.as_ptr(), result.len() as i32)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn result_and_visible_content() {
        let doc = parse(
            "<div class='b_algo'><h2><a href='https://example.org'>Pipa &amp; Fox</a></h2><p>Pesquisa <span hidden>oculta</span>rápida</p></div>",
            true,
        );
        let result: serde_json::Value = serde_json::from_slice(&doc).unwrap();
        assert_eq!(
            result["Links"][0],
            serde_json::json!(["https://example.org", "Pipa & Fox", "Pesquisa rápida"])
        );
    }
}
