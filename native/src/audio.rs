use std::{
    ffi::OsString,
    fs::OpenOptions,
    io::{self, Read, Seek, SeekFrom, Write},
    os::windows::{ffi::OsStringExt, fs::OpenOptionsExt},
    path::Path,
};

fn prepare(path: &Path) -> io::Result<bool> {
    let mut f = OpenOptions::new()
        .read(true)
        .write(true)
        .share_mode(0)
        .open(path)?;
    let total = f.metadata()?.len();
    let mut pos = 12;
    while pos + 8 <= total {
        f.seek(SeekFrom::Start(pos))?;
        let mut header = [0; 8];
        f.read_exact(&mut header)?;
        let length = u32::from_le_bytes(header[4..].try_into().unwrap()) as u64;
        pos += 8;
        if &header[..4] != b"data" {
            pos += length + length % 2;
            continue;
        }
        let count = length.min(total - pos) as usize / 2;
        if count < 4000 {
            return Ok(false);
        }
        let mut block = [0u8; 12800];
        let (mut peak, mut first, mut last, mut active) = (0, usize::MAX, 0, 0);
        for offset in (0..count).step_by(6400) {
            let bytes = &mut block[..(count - offset).min(6400) * 2];
            f.read_exact(bytes)?;
            for (i, frame) in bytes.chunks(640).enumerate() {
                let mut energy = 0i64;
                for pair in frame.as_chunks::<2>().0 {
                    let v = i16::from_le_bytes([pair[0], pair[1]]) as i64;
                    peak = peak.max(v.abs());
                    energy += v * v;
                }
                if energy > (frame.len() / 2) as i64 * 90 * 90 {
                    last = offset / 320 + i;
                    first = first.min(last);
                    active += 1;
                }
            }
        }
        if active < 5 || peak < 280 {
            return Ok(false);
        }
        let (mut begin, mut end) = (0, count);
        if pos + length == total && length.is_multiple_of(2) {
            begin = first.saturating_sub(15) * 320;
            end = count.min((last + 21) * 320);
            if end - begin < 4000 || count - (end - begin) < 6400 {
                begin = 0;
                end = count;
            }
        }
        let gain = if peak < 10000 {
            (16000.0 / peak as f64).min(6.)
        } else {
            1.
        };
        if begin != 0 || gain != 1. {
            for k in (begin..end).step_by(6400) {
                let bytes = &mut block[..(end - k).min(6400) * 2];
                f.seek(SeekFrom::Start(pos + 2 * k as u64))?;
                f.read_exact(bytes)?;
                if gain != 1. {
                    for pair in bytes.as_chunks_mut::<2>().0 {
                        let v = i16::from_le_bytes([pair[0], pair[1]]);
                        pair.copy_from_slice(&((v as f64 * gain) as i16).to_le_bytes());
                    }
                }
                f.seek(SeekFrom::Start(pos + 2 * (k - begin) as u64))?;
                f.write_all(bytes)?;
            }
        }
        if begin != 0 || end != count {
            let size = (2 * (end - begin)) as u32;
            f.set_len(pos + size as u64)?;
            f.seek(SeekFrom::Start(pos - 4))?;
            f.write_all(&size.to_le_bytes())?;
            f.seek(SeekFrom::Start(4))?;
            f.write_all(&((pos + size as u64 - 8) as u32).to_le_bytes())?;
        }
        return Ok(true);
    }
    Ok(false)
}
/// Safety: path points to len UTF-16 units valid for the duration of this call.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_prepare(path: *const u16, len: i32) -> i32 {
    if path.is_null() || !(1..=32767).contains(&len) {
        return -1;
    }
    let name = OsString::from_wide(unsafe { std::slice::from_raw_parts(path, len as usize) });
    prepare(Path::new(&name)).map(i32::from).unwrap_or(-1)
}
#[unsafe(no_mangle)]
extern "C" fn pipa_context(bytes: i64) -> i32 {
    let frames = bytes.clamp(0, 960000).div_euclid(640) + i64::from(bytes % 640 > 0) + 48;
    (((frames + 31) / 32) * 32).clamp(288, 1500) as i32
}
#[test]
fn context_bounds() {
    assert_eq!(pipa_context(0), 288);
    assert_eq!(pipa_context(640 * 240 + 1), 320);
    assert_eq!(pipa_context(i64::MAX), 1500);
}
use std::{
    os::windows::{io::AsRawHandle, process::CommandExt},
    process::Command,
    ptr,
};
#[link(name = "winmm")]
unsafe extern "system" {
    fn mciSendStringW(
        command: *const u16,
        result: *mut u16,
        size: u32,
        hwnd: *mut std::ffi::c_void,
    ) -> u32;
}
#[link(name = "kernel32")]
unsafe extern "system" {
    fn WaitForSingleObject(handle: *mut std::ffi::c_void, timeout: u32) -> u32;
}
fn mci(command: &str) -> i32 {
    let w: Vec<u16> = command.encode_utf16().chain([0]).collect();
    unsafe { mciSendStringW(w.as_ptr(), ptr::null_mut(), 0, ptr::null_mut()) as i32 }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_open() -> i32 {
    mci("open new type waveaudio alias pipa")
}
#[unsafe(no_mangle)]
extern "C" fn pipa_close() {
    mci("close pipa");
}
#[unsafe(no_mangle)]
extern "C" fn pipa_record() -> i32 {
    let mut status = mci(
        "set pipa time format milliseconds bitspersample 16 channels 1 samplespersec 16000 bytespersec 32000 alignment 2",
    );
    if status == 0 {
        status = mci("record pipa");
    }
    if status != 0 {
        pipa_close();
    }
    status
}
/// Safety: path points to len UTF-16 units valid until return.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_save(path: *const u16, len: i32) -> i32 {
    let mut status = mci("stop pipa");
    if status == 0 {
        status = -1;
        if !path.is_null() && (1..=32767).contains(&len) {
            let units = unsafe { std::slice::from_raw_parts(path, len as usize) };
            if let Ok(name) = String::from_utf16(units)
                && !name.contains(['\0', '"'])
            {
                status = mci(&format!("save pipa \"{name}\""));
            }
        }
    }
    pipa_close();
    status
}
fn options(bytes: i64, threads: i32) -> String {
    let ctx = pipa_context(bytes);
    let beam = if bytes < 320000 { 1 } else { 2 };
    let mut args = format!("-t {} -bs {beam} -bo {beam} ", threads.clamp(1, 4));
    if ctx < 1500 {
        args.push_str(&format!("-ac {ctx} "));
    }
    args
}
/// Safety: output points to capacity writable UTF-16 units.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_options(
    bytes: i64,
    threads: i32,
    output: *mut u16,
    capacity: usize,
) -> i32 {
    let args = options(bytes, threads);
    if output.is_null() || args.len() >= capacity {
        return -1;
    }
    for (i, c) in args.encode_utf16().chain([0]).enumerate() {
        unsafe { output.add(i).write(c) }
    }
    0
}
fn transcribe(wav: &Path, threads: i32) -> io::Result<i32> {
    let base = std::env::current_exe()?
        .parent()
        .ok_or(io::ErrorKind::NotFound)?
        .join("voz");
    let args = options(wav.metadata()?.len() as i64, threads);
    let mut child = Command::new(base.join("whisper-cli.exe"))
        .current_dir(base)
        .creation_flags(0x08000000)
        .args(["-m", "ggml-base-q5_1.bin", "-l", "pt"])
        .args(args.split_ascii_whitespace())
        .args(["--prompt", "Pipa, por favor.", "-nt", "-otxt", "-of"])
        .arg(wav)
        .arg("-f")
        .arg(wav)
        .spawn()?;
    let wait = unsafe { WaitForSingleObject(child.as_raw_handle(), 120000) };
    if wait != 0 {
        let _ = child.kill();
        let _ = child.wait();
        return Ok(if wait == 258 { 2 } else { 1 });
    }
    Ok(i32::from(!child.wait()?.success()))
}
/// Safety: path points to len UTF-16 units valid until return.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_transcribe(path: *const u16, len: i32, threads: i32) -> i32 {
    if path.is_null() || !(1..=32767).contains(&len) {
        return 1;
    }
    let name = OsString::from_wide(unsafe { std::slice::from_raw_parts(path, len as usize) });
    transcribe(Path::new(&name), threads).unwrap_or(1)
}
#[test]
fn whisper_settings() {
    assert_eq!(options(160044, 12), "-t 4 -bs 1 -bo 1 -ac 320 ");
    assert_eq!(options(960044, 0), "-t 1 -bs 2 -bo 2 ");
}
