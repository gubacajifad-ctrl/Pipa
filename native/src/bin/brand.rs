// Build-only helper. Copy version metadata from the managed resource and use
// the original artwork for the Windows executable without requiring windres.
use windows::{
    Win32::{
        Foundation::{FreeLibrary, HANDLE},
        System::LibraryLoader::*,
    },
    core::{Error, HSTRING, PCWSTR, Result},
};
const ICON: &[u8] = include_bytes!("../../../assets/Pipa.ico");
fn id(n: usize) -> PCWSTR {
    PCWSTR(n as *const u16)
}
fn put(update: HANDLE, kind: usize, index: usize, data: &[u8]) -> Result<()> {
    unsafe {
        UpdateResourceW(
            update,
            id(kind),
            id(index),
            0,
            Some(data.as_ptr().cast()),
            data.len() as u32,
        )
    }
}
fn stamp(update: HANDLE, version: &[u8]) -> Result<()> {
    put(update, 16, 1, version)?;
    let mut group = ICON[..6].to_vec();
    for i in 0..u16::from_le_bytes([ICON[4], ICON[5]]) {
        let at = 6 + 16 * usize::from(i);
        let entry = &ICON[at..at + 16];
        let len = u32::from_le_bytes(entry[8..12].try_into().unwrap()) as usize;
        let start = u32::from_le_bytes(entry[12..16].try_into().unwrap()) as usize;
        put(update, 3, usize::from(i) + 1, &ICON[start..start + len])?;
        group.extend_from_slice(&entry[..12]);
        group.extend_from_slice(&(i + 1).to_le_bytes());
    }
    put(update, 14, 32512, &group)
}
fn main() -> Result<()> {
    let dir = std::env::args_os()
        .nth(1)
        .map(std::path::PathBuf::from)
        .expect("runtime directory");
    let source = HSTRING::from(dir.join("Pipa.UI.dll").as_os_str());
    let mut args = std::env::args_os().skip(2);
    let output = args.next().map(std::path::PathBuf::from);
    let dest = HSTRING::from(
        output
            .clone()
            .unwrap_or_else(|| dir.join("Pipa.exe"))
            .as_os_str(),
    );
    let mut extra = Vec::new();
    if output.is_some() {
        let manifest = std::fs::read(args.next().expect("manifest"))?;
        extra.push((24, 1, manifest));
        let data = args.next().expect("payload or file list");
        if let Some(remove) = args.next() {
            extra.push((10, 101, std::fs::read(remove)?));
        } else {
            extra.push((10, 102, std::fs::read(data)?));
        }
    }
    unsafe {
        let lib = LoadLibraryExW(&source, None, LOAD_LIBRARY_AS_DATAFILE)?;
        let info = FindResourceW(lib, id(1), id(16));
        let size = SizeofResource(lib, info);
        if size == 0 {
            return Err(Error::from_win32());
        }
        let data = LockResource(LoadResource(lib, info)?);
        if data.is_null() {
            return Err(Error::from_win32());
        }
        let update = BeginUpdateResourceW(&dest, false)?;
        let result = stamp(
            update,
            std::slice::from_raw_parts(data.cast(), size as usize),
        )
        .and_then(|_| {
            extra
                .iter()
                .try_for_each(|(kind, index, data)| put(update, *kind, *index, data))
        });
        EndUpdateResourceW(update, result.is_err())?;
        FreeLibrary(lib)?;
        result
    }
}
