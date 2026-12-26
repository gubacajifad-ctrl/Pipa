use base64::prelude::*;
use std::{
    ffi::OsString,
    fs::{self, File, OpenOptions},
    io::{self, Read, Seek, SeekFrom, Write},
    os::windows::ffi::{OsStrExt, OsStringExt},
    path::{Path, PathBuf},
    ptr::{null, null_mut},
};
use windows_sys::Win32::{
    Foundation::LocalFree,
    Security::Cryptography::{
        CRYPT_INTEGER_BLOB, CRYPTPROTECT_UI_FORBIDDEN, CryptProtectData, CryptUnprotectData,
    },
    Storage::FileSystem::{MoveFileW, ReplaceFileW},
};

fn dpapi(data: &[u8], seal: bool) -> io::Result<Vec<u8>> {
    let input = CRYPT_INTEGER_BLOB {
        cbData: data
            .len()
            .try_into()
            .map_err(|_| io::ErrorKind::InvalidInput)?,
        pbData: data.as_ptr().cast_mut(),
    };
    let mut output = CRYPT_INTEGER_BLOB {
        pbData: null_mut(),
        cbData: 0,
    };
    // DPAPI owns the returned allocation. No machine scope or optional entropy.
    unsafe {
        let success = if seal {
            CryptProtectData(
                &input,
                null(),
                null(),
                null(),
                null(),
                CRYPTPROTECT_UI_FORBIDDEN,
                &mut output,
            )
        } else {
            CryptUnprotectData(
                &input,
                null_mut(),
                null(),
                null(),
                null(),
                CRYPTPROTECT_UI_FORBIDDEN,
                &mut output,
            )
        };
        if success == 0 {
            return Err(io::Error::last_os_error());
        }
        let mut bytes = Vec::new();
        if !output.pbData.is_null() {
            let buf = std::slice::from_raw_parts_mut(output.pbData, output.cbData as usize);
            bytes.extend_from_slice(buf);
            for v in buf {
                std::ptr::write_volatile(v, 0);
            }
            LocalFree(output.pbData.cast());
        }
        Ok(bytes)
    }
}
fn wide(p: &Path) -> Vec<u16> {
    p.as_os_str().encode_wide().chain([0]).collect()
}
fn persist(path: &Path, temp: &Path, data: &[u8]) -> io::Result<()> {
    let encrypted = dpapi(data, true)?;
    let mut f = File::create_new(temp)?;
    let result = (|| {
        f.write_all(&encrypted)?;
        f.sync_all()?;
        drop(f);
        if path.try_exists()? {
            if unsafe {
                ReplaceFileW(
                    wide(path).as_ptr(),
                    wide(temp).as_ptr(),
                    null(),
                    0,
                    null(),
                    null(),
                )
            } == 0
            {
                return Err(io::Error::last_os_error());
            }
        } else {
            if unsafe { MoveFileW(wide(temp).as_ptr(), wide(path).as_ptr()) } == 0 {
                return Err(io::Error::last_os_error());
            }
        }
        Ok(())
    })();
    if result.is_err() {
        let _ = fs::remove_file(temp);
    }
    result
}

// Visit encrypted lines newest first. Keep the cursor on a byte boundary for CRLF and LF.
fn page<R: Read + Seek>(
    f: &mut R,
    cursor: i64,
    mut limit: usize,
    mut emit: impl FnMut(&[u8]),
) -> io::Result<i64> {
    let len = f.seek(SeekFrom::End(0))?;
    let mut pos = len.min(cursor as u64);
    let mut end = pos;
    let mut block = [0; 8192];
    let mut line = Vec::new();
    while pos > 0 && limit > 0 {
        let count = pos.min(block.len() as u64) as usize;
        pos -= count as u64;
        f.seek(SeekFrom::Start(pos))?;
        f.read_exact(&mut block[..count])?;
        for i in (0..count).rev() {
            if !matches!(block[i], b'\r' | b'\n') {
                continue;
            }
            let start = pos + i as u64 + 1;
            if end > start {
                line.clear();
                if end - start <= 16777216 {
                    line.resize((end - start) as usize, 0);
                    f.seek(SeekFrom::Start(start))?;
                    f.read_exact(&mut line)?;
                }
                emit(&line);
                limit -= 1;
            }
            end = start - 1;
            if limit == 0 {
                break;
            }
        }
    }
    if limit > 0 && end > 0 {
        line.clear();
        if end <= 16777216 {
            line.resize(end as usize, 0);
            f.rewind()?;
            f.read_exact(&mut line)?;
        }
        emit(&line);
        end = 0;
    }
    Ok(end as i64)
}
type Sink = extern "C" fn(*const u8, i32);
fn emit(sink: Sink, bytes: &[u8]) {
    sink(bytes.as_ptr(), bytes.len() as i32)
}
/// Safety: path fields are valid UTF-16 slices, data a valid byte slice, sink synchronous.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_store(
    op: i32,
    path: *const u16,
    n: usize,
    tmp: *const u16,
    m: usize,
    data: *const u8,
    size: usize,
    cursor: i64,
    count: i32,
    sink: Sink,
) -> i64 {
    let path_of = |p: *const u16, len: usize| {
        PathBuf::from(OsString::from_wide(unsafe {
            std::slice::from_raw_parts(p, len)
        }))
    };
    if path.is_null() || n > 32767 || m > 32767 || size > i32::MAX as usize {
        return -1;
    }
    let file = path_of(path, n);
    let bytes = if size == 0 {
        &[][..]
    } else if data.is_null() {
        return -1;
    } else {
        unsafe { std::slice::from_raw_parts(data, size) }
    };
    let run = || -> io::Result<i64> {
        match op {
            0 => emit(sink, &dpapi(&fs::read(file)?, false)?),
            1 if !tmp.is_null() => persist(&file, &path_of(tmp, m), bytes)?,
            2 => {
                let mut line = BASE64_STANDARD.encode(dpapi(bytes, true)?);
                line.push_str("\r\n");
                OpenOptions::new()
                    .create(true)
                    .append(true)
                    .open(file)?
                    .write_all(line.as_bytes())?;
            }
            3 => {
                let encrypted = BASE64_STANDARD
                    .decode(bytes)
                    .map_err(|_| io::ErrorKind::InvalidData)?;
                emit(sink, &dpapi(&encrypted, false)?);
            }
            4 if count > 0 => {
                return page(&mut File::open(file)?, cursor, count as usize, |line| {
                    emit(sink, line)
                });
            }
            _ => return Err(io::ErrorKind::InvalidInput.into()),
        }
        Ok(0)
    };
    run().unwrap_or(-1)
}
#[test]
fn pages_cross_blocks() {
    let long = "x".repeat(17300);
    let mut input = io::Cursor::new(format!("first\r\n{long}\n\nlast"));
    let mut rows = Vec::new();
    let mut cursor = -1;
    for _ in 0..3 {
        cursor = page(&mut input, cursor, 1, |s| rows.push(s.to_vec())).unwrap();
    }
    assert_eq!(cursor, 0);
    assert_eq!(
        rows,
        vec![b"last".to_vec(), long.into_bytes(), b"first".to_vec()]
    );
}
#[test]
fn local_roundtrip() {
    let secret = "Fox · teste".as_bytes();
    let encoded = dpapi(secret, true).unwrap();
    assert_ne!(secret, &encoded[..]);
    assert_eq!(dpapi(&encoded, false).unwrap(), secret);
    assert!(dpapi(b"invalid", false).is_err());
}
