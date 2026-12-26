use serde_json::Value;
use std::{
    ffi::c_void,
    ptr::{null, null_mut},
    sync::OnceLock,
};
use windows_sys::Win32::Networking::WinHttp::*;

struct Handle(*mut c_void);
impl Handle {
    fn new(p: *mut c_void) -> Result<Self, i32> {
        if p.is_null() { Err(-1) } else { Ok(Self(p)) }
    }
    fn option(&self, name: u32, value: u32) -> Result<(), i32> {
        check(unsafe { WinHttpSetOption(self.0, name, (&value as *const u32).cast(), 4) })
    }
}
impl Drop for Handle {
    fn drop(&mut self) {
        unsafe {
            WinHttpCloseHandle(self.0);
        }
    }
}
// Only the session is shared. Each call owns its connection and request handles.
struct Session(Handle);
unsafe impl Send for Session {}
unsafe impl Sync for Session {}
static SESSION: OnceLock<Session> = OnceLock::new();
fn check(ok: i32) -> Result<(), i32> {
    if ok == 0 { Err(-1) } else { Ok(()) }
}
fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain([0]).collect()
}
fn request(meta: &Value, body: &[u8], stop: extern "C" fn() -> i32) -> Result<(i32, Vec<u8>), i32> {
    let field = |k: &str| meta[k].as_str().ok_or(-2);
    let host = field("host")?;
    let port = u16::try_from(meta["port"].as_u64().ok_or(-2)?).map_err(|_| -2)?;
    let path = field("path")?;
    let key = field("key")?;
    let mime = field("mime")?;
    let secure = meta["secure"].as_bool().ok_or(-2)?;
    if !secure && !matches!(host, "localhost" | "127.0.0.1" | "::1")
        || !path.starts_with('/')
        || [host, path, key, mime]
            .iter()
            .any(|s| s.chars().any(char::is_control))
    {
        return Err(-2);
    }
    let post = !mime.is_empty();
    let mut headers = String::from("Accept: application/json\r\n");
    if post {
        headers.push_str(&format!("Content-Type: {mime}\r\n"))
    }
    if !key.is_empty() {
        if key
            .get(..6)
            .is_some_and(|p| p.eq_ignore_ascii_case("nvapi-"))
            && host != "integrate.api.nvidia.com"
        {
            return Err(-3);
        }
        let mut auth = meta["auth"].as_i64().ok_or(-2)?;
        if host == "api.anthropic.com" {
            headers.push_str("anthropic-version: 2023-06-01\r\n");
            if auth == 0 {
                auth = 2
            }
        }
        let prefix = match auth {
            0 | 1 => "Authorization: Bearer ",
            2 => "x-api-key: ",
            3 => "api-key: ",
            4 => "x-goog-api-key: ",
            _ => return Err(-2),
        };
        headers.push_str(prefix);
        headers.push_str(key);
        headers.push_str("\r\n");
    }
    if stop() != 0 {
        return Err(-4);
    }
    unsafe {
        if SESSION.get().is_none() {
            let h = Handle::new(WinHttpOpen(
                wide("PipaDesktop/2.0").as_ptr(),
                WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY,
                null(),
                null(),
                0,
            ))?;
            let _ = SESSION.set(Session(h));
        }
        let session = &SESSION.get().ok_or(-1)?.0;
        let connection = Handle::new(WinHttpConnect(session.0, wide(host).as_ptr(), port, 0))?;
        let verb = wide(if post { "POST" } else { "GET" });
        let req = Handle::new(WinHttpOpenRequest(
            connection.0,
            verb.as_ptr(),
            wide(path).as_ptr(),
            null(),
            null(),
            null(),
            if secure { WINHTTP_FLAG_SECURE } else { 0 },
        ))?;
        req.option(
            WINHTTP_OPTION_DISABLE_FEATURE,
            WINHTTP_DISABLE_REDIRECTS | WINHTTP_DISABLE_COOKIES | WINHTTP_DISABLE_AUTHENTICATION,
        )?;
        req.option(WINHTTP_OPTION_DECOMPRESSION, 3)?;
        let timeout = if post { 100000 } else { 20000 };
        check(WinHttpSetTimeouts(
            req.0, timeout, timeout, timeout, timeout,
        ))?;
        let headers = wide(&headers);
        if stop() != 0 {
            return Err(-4);
        }
        check(WinHttpSendRequest(
            req.0,
            headers.as_ptr(),
            (headers.len() - 1) as u32,
            body.as_ptr().cast(),
            body.len() as u32,
            body.len() as u32,
            0,
        ))?;
        check(WinHttpReceiveResponse(req.0, null_mut()))?;
        let mut status = 0i32;
        let mut len = 4;
        check(WinHttpQueryHeaders(
            req.0,
            WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER,
            null(),
            (&mut status as *mut i32).cast(),
            &mut len,
            null_mut(),
        ))?;
        let mut response = Vec::new();
        if (200..300).contains(&status) {
            let mut buf = [0u8; 16384];
            loop {
                if stop() != 0 {
                    return Err(-4);
                }
                let mut n = 0;
                check(WinHttpReadData(
                    req.0,
                    buf.as_mut_ptr().cast(),
                    buf.len() as u32,
                    &mut n,
                ))?;
                if n == 0 {
                    break;
                }
                if response.len() + n as usize > 16 * 1024 * 1024 {
                    return Err(-5);
                }
                response.extend_from_slice(&buf[..n as usize]);
            }
        }
        Ok((status, response))
    }
}
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_request(
    meta: *const u8,
    n: i32,
    data: *const u8,
    len: i32,
    stop: extern "C" fn() -> i32,
    emit: extern "C" fn(*const u8, i32),
) -> i32 {
    if meta.is_null() || n <= 0 || len < 0 || len > 0 && data.is_null() {
        return -2;
    }
    let Ok(info) = serde_json::from_slice(unsafe { std::slice::from_raw_parts(meta, n as usize) })
    else {
        return -2;
    };
    let body = if len == 0 {
        &[]
    } else {
        unsafe { std::slice::from_raw_parts(data, len as usize) }
    };
    match exchange(&info, body, stop) {
        Ok((code, bytes)) => {
            emit(bytes.as_ptr(), bytes.len() as i32);
            code
        }
        Err(e) => e,
    }
}
fn exchange(
    info: &Value,
    body: &[u8],
    stop: extern "C" fn() -> i32,
) -> Result<(i32, Vec<u8>), i32> {
    if info["fast"] == true
        && info["host"] == "integrate.api.nvidia.com"
        && let Ok(input) = serde_json::from_slice::<Value>(body)
        && input["model"] == "nvidia/nemotron-3.5-super-vl-120b-a12b"
        && input["messages"].is_array()
    {
        let options = serde_json::json!({"model":input["model"],"messages":input["messages"],"chat_template_kwargs":{"enable_thinking":false}});
        let fast = serde_json::to_vec(&options).map_err(|_| -2)?;
        let result = request(info, &fast, stop)?;
        if !matches!(result.0, 400 | 422) {
            return Ok(result);
        }
    }
    request(info, body, stop)
}
fn models(input: &Value) -> Option<Vec<&str>> {
    let list = input
        .get("data")
        .or_else(|| input.get("models"))
        .unwrap_or(input)
        .as_array()?;
    let mut names: Vec<_> = list
        .iter()
        .filter_map(|item| {
            item.get("id")
                .or_else(|| item.get("name"))
                .unwrap_or(item)
                .as_str()
        })
        .map(str::trim)
        .filter(|name| !name.is_empty())
        .collect();
    names.sort_unstable_by(|a, b| a.encode_utf16().cmp(b.encode_utf16()));
    names.dedup();
    Some(names)
}
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_models(
    body: *const u8,
    len: i32,
    emit: extern "C" fn(*const u8, i32),
) -> i32 {
    if body.is_null() || !(1..=16777216).contains(&len) {
        return 0;
    }
    let Ok(value) =
        serde_json::from_slice(unsafe { std::slice::from_raw_parts(body, len as usize) })
    else {
        return 0;
    };
    let Some(ids) = models(&value) else { return 0 };
    for id in ids {
        emit(id.as_ptr(), id.len() as i32)
    }
    1
}
#[test]
fn model_formats() {
    for input in [
        serde_json::json!({"data":[{"id":"b"},{"id":"a"}]}),
        serde_json::json!({"models":[{"name":"a"},{"name":"b"}]}),
        serde_json::json!([" b ", "a", "b", null]),
    ] {
        assert_eq!(models(&input).unwrap(), ["a", "b"]);
    }
    assert!(models(&Value::Null).is_none());
}
