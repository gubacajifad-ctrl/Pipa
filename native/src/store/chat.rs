use super::*;
use serde_json::{Value, json};
use std::{
    io::{BufRead, BufReader},
    os::windows::fs::MetadataExt,
};

pub(super) fn label(text: &str) -> String {
    let mut title = String::new();
    let mut units = 0;
    for word in text.split_whitespace() {
        if !title.is_empty() {
            title.push(' ');
            units += 1;
        }
        for ch in word.chars() {
            units += ch.len_utf16();
            if units > 86 {
                while title.encode_utf16().count() > 85 {
                    title.pop();
                }
                title.push('…');
                return title;
            }
            title.push(ch);
        }
    }
    title
}
fn first_title(file: &Path) -> Option<String> {
    let mut line = String::new();
    BufReader::new(File::open(file).ok()?)
        .take(16 << 20)
        .read_line(&mut line)
        .ok()?;
    let data = decode(line.as_bytes())?;
    Some(label(std::str::from_utf8(data.bytes()).ok()?.get(1..)?))
}
pub(super) fn decode(line: &[u8]) -> Option<ProtectedBuffer> {
    let line = std::str::from_utf8(line)
        .ok()?
        .trim()
        .trim_start_matches('\u{feff}');
    let raw = BASE64_STANDARD.decode(line).ok()?;
    let message = dpapi(&raw, false).ok()?;
    if !matches!(message.bytes().first(), Some(b'U' | b'P')) {
        return None;
    }
    Some(message)
}
fn metadata(file: &Path) -> io::Result<Value> {
    let data = dpapi(&fs::read(file)?, false)?;
    let meta: Value = serde_json::from_slice(data.bytes())?;
    if meta["Title"].as_str().is_none_or(|s| s.trim().is_empty()) {
        return Err(io::ErrorKind::InvalidData.into());
    }
    Ok(meta)
}
fn record(path: &Path, legacy: bool, sink: Sink) -> io::Result<()> {
    let info = match path.symlink_metadata() {
        Err(e) if e.kind() == io::ErrorKind::NotFound => return Ok(()),
        other => other?,
    };
    if !info.is_file() || info.len() == 0 {
        return Ok(());
    }
    let (meta, warning) = match metadata(&path.with_extension("chat.meta")) {
        Ok(m) => (m, false),
        Err(e) => (Value::Null, e.kind() != io::ErrorKind::NotFound),
    };
    let title = match meta["Title"].as_str() {
        Some(s) => s.to_owned(),
        None if legacy => "Conversas anteriores".into(),
        None => first_title(path).unwrap_or_else(|| "Conversa salva".into()),
    };
    let item = json!({"FileName":path.to_string_lossy(),"Modified":info.last_write_time(),"Warning":warning,
 "Title":title,"Project":meta["Project"].as_str(),"Pinned":meta["Pinned"].as_bool().unwrap_or(false)});
    emit(sink, &serde_json::to_vec(&item)?);
    Ok(())
}
pub(super) fn index(settings: &Path, sink: Sink) -> io::Result<()> {
    record(&settings.with_extension("chat"), true, sink)?;
    let entries = match fs::read_dir(settings.with_extension("chats")) {
        Err(e) if e.kind() == io::ErrorKind::NotFound => return Ok(()),
        other => other?,
    };
    for entry in entries {
        let file = entry?.path();
        if file
            .extension()
            .is_some_and(|ext| ext.eq_ignore_ascii_case("chat"))
            && file
                .file_stem()
                .and_then(|s| s.to_str())
                .is_some_and(|s| s.len() == 32 && s.bytes().all(|b| b.is_ascii_hexdigit()))
        {
            record(&file, false, sink)?
        }
    }
    Ok(())
}
pub(super) fn remove(file: &Path) -> io::Result<()> {
    for p in [file.with_extension("chat.meta").as_path(), file] {
        if let Err(e) = fs::remove_file(p)
            && e.kind() != io::ErrorKind::NotFound
        {
            return Err(e);
        }
    }
    Ok(())
}

#[test]
fn chat_titles() {
    assert_eq!(label(" Oi\n  Pipa "), "Oi Pipa");
    assert_eq!(
        label(&format!("{}🦊!", "a".repeat(84))),
        format!("{}…", "a".repeat(84))
    );
}
