// Local calendar time matches the Windows scheduler and existing ticket files.
use crate::{agenda::next, identity::sid, reminders::*, store};
use chrono::{Datelike, Duration, NaiveDate as Date, NaiveDateTime as Time, Timelike};
use serde_json::{Value, json};
use std::{
    fs,
    path::{Path, PathBuf},
    time::SystemTime,
};
use windows::{
    Win32::{
        Foundation::{CloseHandle, HANDLE, WAIT_ABANDONED, WAIT_OBJECT_0, WAIT_TIMEOUT},
        System::{Com::CoCreateGuid, Threading::*},
    },
    core::{HRESULT, HSTRING, PCWSTR},
};

type Result<T> = std::result::Result<T, Box<dyn std::error::Error>>;
const DATE: &str = "%Y-%m-%d";
const STAMP: &str = "%Y%m%d%H%M";
const DAY: i64 = 864000000000;
fn text(v: &Value) -> &str {
    v.as_str().unwrap_or_default()
}
fn now() -> Time {
    let t = unsafe { windows::Win32::System::SystemInformation::GetLocalTime() };
    Date::from_ymd_opt(t.wYear.into(), t.wMonth.into(), t.wDay.into())
        .and_then(|d| d.and_hms_opt(t.wHour.into(), t.wMinute.into(), t.wSecond.into()))
        .expect("Windows local time")
}
fn floor(t: Time) -> Time {
    t.date().and_hms_opt(t.hour(), t.minute(), 0).unwrap_or(t)
}
fn id() -> Result<String> {
    Ok(format!("{:032x}", unsafe { CoCreateGuid()? }.to_u128()))
}
fn valid(token: &str) -> bool {
    token.len() == 32
        && token
            .bytes()
            .all(|b| b.is_ascii_hexdigit() && !b.is_ascii_uppercase())
}
fn day_index(day: &str) -> Option<i32> {
    Some(Date::parse_from_str(day, DATE).ok()?.num_days_from_ce() - 1)
}
fn ticks(t: Time) -> i64 {
    i64::from(t.num_days_from_ce() - 1) * DAY + i64::from(t.num_seconds_from_midnight()) * 10000000
}
fn completed(item: &Value, day: &str) -> bool {
    if item["daily"] == true {
        item["completed"]
            .as_array()
            .is_some_and(|l| l.iter().any(|s| s == day))
    } else {
        item["done"] == true
    }
}
#[derive(Debug)]
struct Due {
    index: usize,
    day: String,
    at: Time,
}
impl Due {
    fn ticket(&self, cfg: &Value) -> String {
        format!(
            "{}|{}|{}",
            text(&cfg["items"][self.index]["id"]),
            self.day,
            self.at.format(STAMP)
        )
    }
}
fn upcoming(cfg: &Value, from: Time) -> Vec<Due> {
    let mut out = Vec::new();
    if cfg["reminders"] == false {
        return out;
    }
    for (index, i) in cfg["items"].as_array().into_iter().flatten().enumerate() {
        if text(&i["time"]).is_empty() {
            continue;
        }
        let Ok(start) = Time::parse_from_str(
            &format!("{} {}", text(&i["date"]), text(&i["time"])),
            "%Y-%m-%d %H:%M",
        ) else {
            continue;
        };
        let day = text(&i["snoozeDay"]);
        if let Ok(at) = Time::parse_from_str(text(&i["snooze"]), STAMP) {
            if at >= from && !completed(i, day) {
                out.push(Due {
                    index,
                    day: day.into(),
                    at,
                })
            }
        }
        let daily = i["daily"] == true;
        let mut skip = Vec::new();
        if daily {
            skip.extend(
                i["completed"]
                    .as_array()
                    .into_iter()
                    .flatten()
                    .filter_map(|d| day_index(text(d))),
            )
        }
        skip.extend(day_index(day));
        let n = next(
            ticks(start),
            ticks(from),
            daily,
            i["done"] == true,
            &mut skip,
        );
        if n >= 0 {
            let at = start + Duration::days((n - ticks(start)) / DAY);
            out.push(Due {
                index,
                day: at.date().to_string(),
                at,
            });
        }
    }
    out.sort_by_key(|d| d.at);
    out
}

struct Lock(HANDLE);
impl Lock {
    fn take(name: &str, ms: u32) -> Result<Option<Self>> {
        unsafe {
            let h = CreateMutexW(None, false, &HSTRING::from(name))?;
            match WaitForSingleObject(h, ms) {
                WAIT_OBJECT_0 | WAIT_ABANDONED => Ok(Some(Self(h))),
                other => {
                    CloseHandle(h)?;
                    if other == WAIT_TIMEOUT {
                        Ok(None)
                    } else {
                        Err("Falha no bloqueio da agenda".into())
                    }
                }
            }
        }
    }
}
impl Drop for Lock {
    fn drop(&mut self) {
        unsafe {
            let _ = ReleaseMutex(self.0);
            let _ = CloseHandle(self.0);
        }
    }
}
struct Calendar {
    test: bool,
    dir: PathBuf,
    file: PathBuf,
    single: String,
}
fn recent(path: &Path) -> Result<bool> {
    let age = SystemTime::now()
        .duration_since(fs::metadata(path)?.modified()?)
        .unwrap_or_default();
    Ok(age.as_secs() < 172800)
}
fn xml(title: &str, scheme: &str, token: &str, at: Time) -> String {
    let title = title
        .replace('&', "&amp;")
        .replace('<', "&lt;")
        .replace('>', "&gt;")
        .replace('"', "&quot;")
        .replace('\'', "&apos;");
    let time = at.format("%d/%m %H:%M");
    format!(
        r#"<toast scenario="reminder" activationType="protocol" launch="{scheme}:open"><visual><binding template="ToastGeneric"><text>{title}</text><text>Agenda da Pipa · {time}</text></binding></visual><actions><action activationType="protocol" content="Adiar 10 min" arguments="{scheme}:later-{token}"/><action activationType="protocol" content="Concluir" arguments="{scheme}:done-{token}"/></actions></toast>"#
    )
}
impl Calendar {
    fn new(test: bool) -> Result<Self> {
        let data = std::env::current_exe()?.with_file_name("Dados");
        let suffix = if test { "Test" } else { "" };
        Ok(Self {
            test,
            dir: data.join(format!("Agenda{suffix}")),
            file: data.join(if test {
                "agenda-fixture.dat"
            } else {
                "PipaFox.dat"
            }),
            single: format!(r"Local\PipaDesktop_v2{suffix}"),
        })
    }
    fn scheme(&self) -> &str {
        if self.test {
            "pipa-agendatest"
        } else {
            "pipa-agenda"
        }
    }
    fn save(&self, cfg: &Value) -> Result<()> {
        store::persist(
            &self.file,
            &self.file.with_extension(format!("{}.tmp", id()?)),
            &serde_json::to_vec(cfg)?,
        )?;
        Ok(())
    }
    fn schedule(&self, at: Option<Time>) -> Result<()> {
        let suffix = if self.test { "Test" } else { "" };
        let name = HSTRING::from(format!("Pipa - Agenda{suffix} - {}", sid()?));
        let name = PCWSTR(name.as_ptr());
        let status = if let Some(t) = at {
            let t = t.max(now() + Duration::seconds(3));
            let start = HSTRING::from(t.format("%Y-%m-%dT%H:%M:%S").to_string());
            let end = HSTRING::from(
                (t.date() + Duration::days(2))
                    .format("%Y-%m-%dT00:00:00")
                    .to_string(),
            );
            unsafe { pipa_schedule(name, PCWSTR(start.as_ptr()), PCWSTR(end.as_ptr())) }
        } else {
            unsafe { pipa_schedule(name, PCWSTR::null(), PCWSTR::null()) }
        };
        HRESULT(status).ok()?;
        Ok(())
    }
    fn marker(&self, d: &Due, cfg: &Value) -> Result<PathBuf> {
        let id = text(&cfg["items"][d.index]["id"]);
        if !valid(id) {
            return Err("Identificador de lembrete inválido".into());
        }
        Ok(self.dir.join(format!("{}.{}.sent", id, d.at.format(STAMP))))
    }
    fn lock(&self) -> Result<Lock> {
        Lock::take(&format!("{}Agenda", self.single), 15000)?.ok_or_else(|| "Agenda ocupada".into())
    }
    fn plan(&self, cfg: &Value, mut from: Time, retain: bool) -> Result<()> {
        fs::create_dir_all(&self.dir)?;
        let path = self.dir.join("next.txt");
        if retain && path.try_exists()? {
            if let Ok(at) = Time::parse_from_str(&fs::read_to_string(&path)?, STAMP) {
                if at < from && at >= from - Duration::days(1) {
                    from = at
                }
            }
        }
        loop {
            let list = upcoming(cfg, from);
            let Some(first) = list.first() else {
                self.schedule(None)?;
                if path.try_exists()? {
                    fs::remove_file(path)?
                }
                return Ok(());
            };
            for d in list.iter().take_while(|d| d.at == first.at) {
                if self.marker(d, cfg)?.try_exists()? {
                    continue;
                }
                let tmp = path.with_extension("tmp");
                fs::write(&tmp, d.at.format(STAMP).to_string())?;
                let result = self
                    .schedule(Some(d.at))
                    .and_then(|_| Ok(fs::rename(&tmp, &path)?));
                if result.is_err() {
                    let _ = fs::remove_file(tmp);
                }
                return result;
            }
            from = first.at + Duration::minutes(1);
        }
    }
    fn refresh(&self, cfg: &Value) -> Result<()> {
        let _lock = self.lock()?;
        self.plan(cfg, floor(now()), true)
    }
    fn install(&self) -> Result<()> {
        HRESULT(pipa_register(self.test.into())).ok()?;
        let mut cfg = if self.file.try_exists()? {
            store::read_config(&self.file)?
        } else {
            json!({})
        };
        if let Some(items) = cfg["items"].as_array_mut() {
            let mut changed = false;
            for i in items {
                if i.is_object() && !valid(text(&i["id"])) {
                    i["id"] = id()?.into();
                    changed = true;
                }
            }
            if changed {
                cfg["agendaIds"] = true.into();
                self.save(&cfg)?
            }
        }
        self.refresh(&cfg)
    }
    fn deliver(&self) -> Result<()> {
        let _lock = self.lock()?;
        let file = self.dir.join("next.txt");
        let cfg = store::read_config(&self.file)?;
        let now = floor(now());
        if !file.try_exists()? {
            return self.plan(&cfg, now, false);
        }
        let at = Time::parse_from_str(&fs::read_to_string(file)?, STAMP)?;
        if at > now {
            return self.schedule(Some(at));
        }
        for entry in fs::read_dir(&self.dir)? {
            let path = entry?.path();
            if matches!(
                path.extension().and_then(|s| s.to_str()),
                Some("sent" | "ticket")
            ) && !recent(&path)?
            {
                fs::remove_file(path)?
            }
        }
        for d in upcoming(&cfg, at.max(now - Duration::days(1)))
            .iter()
            .take_while(|d| d.at <= now)
        {
            let marker = self.marker(d, &cfg)?;
            if marker.try_exists()? {
                continue;
            }
            let token = id()?;
            let title = text(&cfg["items"][d.index]["title"]);
            let xml = HSTRING::from(xml(title, self.scheme(), &token, d.at));
            let tag = HSTRING::from(&token[..16]);
            fs::write(self.dir.join(format!("{token}.ticket")), d.ticket(&cfg))?;
            HRESULT(unsafe {
                pipa_toast(self.test.into(), PCWSTR(xml.as_ptr()), PCWSTR(tag.as_ptr()))
            })
            .ok()?;
            fs::write(marker, [])?;
        }
        self.plan(&cfg, now + Duration::minutes(1), false)
    }
    fn apply(&self, uri: &str) -> Result<i32> {
        let Some((action, token)) = uri
            .strip_prefix(self.scheme())
            .and_then(|s| s.strip_prefix(':'))
            .and_then(|s| s.split_once('-'))
        else {
            return Ok(2);
        };
        if !matches!(action, "later" | "done") || !valid(token) {
            return Ok(2);
        }
        let ticket = self.dir.join(format!("{token}.ticket"));
        if !ticket.try_exists()? || !recent(&ticket)? {
            return Ok(2);
        }
        fs::rename(ticket, self.dir.join(format!("{token}.{action}.request")))?;
        if let Some(_lock) = Lock::take(&self.single, 300)? {
            self.drain(&mut store::read_config(&self.file)?)?;
        } else {
            unsafe {
                let event = OpenEventW(
                    EVENT_MODIFY_STATE,
                    false,
                    &HSTRING::from(format!("{}Pending", self.single)),
                )?;
                let sent = SetEvent(event);
                CloseHandle(event)?;
                sent?;
            }
        }
        Ok(0)
    }
    fn drain(&self, cfg: &mut Value) -> Result<bool> {
        if !self.dir.try_exists()? {
            return Ok(false);
        }
        let mut changed = false;
        for entry in fs::read_dir(&self.dir)? {
            let path = entry?.path();
            if path.extension().is_none_or(|s| s != "request") {
                continue;
            }
            let stem = path.file_stem().and_then(|x| x.to_str()).unwrap_or("");
            let Some((token, action)) = stem.split_once('.') else {
                continue;
            };
            if !valid(token) || !matches!(action, "done" | "later") {
                continue;
            }
            if update(cfg, &fs::read_to_string(&path)?, action, now()) {
                self.save(cfg)?;
                changed = true;
            }
            fs::remove_file(path)?;
        }
        if changed {
            self.refresh(cfg)?
        }
        Ok(changed)
    }
}
fn update(cfg: &mut Value, ticket: &str, action: &str, now: Time) -> bool {
    let Some((_, stamp)) = ticket.rsplit_once('|') else {
        return false;
    };
    let Ok(at) = Time::parse_from_str(stamp, STAMP) else {
        return false;
    };
    let Some(d) = upcoming(cfg, at)
        .into_iter()
        .find(|d| d.at == at && d.ticket(cfg) == ticket)
    else {
        return false;
    };
    let i = &mut cfg["items"][d.index];
    match action {
        "done" => {
            if i["daily"] == true {
                if !i["completed"].is_array() {
                    i["completed"] = json!([])
                }
                if let Some(list) = i["completed"].as_array_mut() {
                    list.push(d.day.clone().into())
                }
            } else {
                i["done"] = true.into()
            }
            if i["snoozeDay"] == d.day {
                i["snooze"] = "".into();
                i["snoozeDay"] = "".into()
            }
        }
        "later" => {
            i["snooze"] = (now + Duration::minutes(10))
                .format(STAMP)
                .to_string()
                .into();
            i["snoozeDay"] = d.day.into();
        }
        _ => return false,
    }
    true
}

fn execute(op: i32, test: bool, data: &[u8]) -> Result<i32> {
    let cal = Calendar::new(test)?;
    match op {
        0 => cal.install()?,
        1 => cal.deliver()?,
        2 => return cal.apply(std::str::from_utf8(data)?),
        3 => cal.refresh(&serde_json::from_slice(data)?)?,
        4 if !cal.file.try_exists()? || !cal.dir.try_exists()? => return Ok(0),
        4 => return Ok(cal.drain(&mut store::read_config(&cal.file)?)?.into()),
        _ => return Ok(2),
    }
    Ok(0)
}
// Both the launcher and the configuration window use this single entry point.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_agenda(op: i32, test: i32, data: *const u8, len: i32) -> i32 {
    let bytes = if len == 0 {
        &[][..]
    } else if data.is_null() || !(1..=16777216).contains(&len) {
        return -1;
    } else {
        unsafe { std::slice::from_raw_parts(data, len as usize) }
    };
    execute(op, test != 0, bytes).unwrap_or_else(|e| {
        eprintln!("Agenda: {e}");
        -1
    })
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn ticket_roundtrip() {
        let mut cfg = json!({"items":[{"title":"Água","date":"2026-12-24","time":"08:00","id":"abc","daily":true,"completed":["2026-12-24"]}]});
        let start = Time::parse_from_str("202612240800", STAMP).unwrap();
        let due = upcoming(&cfg, start);
        assert_eq!(due[0].at, start + Duration::days(1));
        let original = due[0].ticket(&cfg);
        assert!(update(
            &mut cfg,
            &original,
            "later",
            due[0].at + Duration::minutes(125)
        ));
        let after = upcoming(&cfg, start);
        assert_eq!(after.len(), 2);
        assert_eq!(after[0].at, due[0].at + Duration::minutes(135));
        assert_eq!(after[1].at, start + Duration::days(2));
        let ticket = after[0].ticket(&cfg);
        assert!(update(&mut cfg, &ticket, "done", after[0].at));
        assert!(!update(&mut cfg, &ticket, "done", after[0].at));
        assert_eq!(upcoming(&cfg, start)[0].at, start + Duration::days(2));
        cfg["reminders"] = false.into();
        assert!(upcoming(&cfg, start).is_empty());
    }
    #[test]
    fn ticket_paths() {
        assert!(valid(&id().unwrap()));
        assert!(!valid("../abc"));
        assert!(
            xml("Água & <café>", "pipa-agenda", "123", now()).contains("Água &amp; &lt;café&gt;")
        );
    }
}
