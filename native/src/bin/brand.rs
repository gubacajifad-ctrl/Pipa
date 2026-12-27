// Build-only helper for the Windows executable, installer and uninstaller.
use windows::{
    Win32::{Foundation::HANDLE, System::LibraryLoader::*},
    core::{HSTRING, PCWSTR, Result},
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

// VS_VERSIONINFO uses byte lengths for binary values, UTF-16 unit counts
// for strings, and DWORD alignment between sibling blocks.
#[derive(Default)]
struct Resource(Vec<u16>);
impl Resource {
    fn align(&mut self) {
        if self.0.len() % 2 != 0 {
            self.0.push(0)
        }
    }
    fn block(&mut self, name: &str, kind: u16, len: u16, fill: impl FnOnce(&mut Self)) {
        self.align();
        let offset = self.0.len();
        self.0.extend([0, len, kind]);
        self.0.extend(name.encode_utf16().chain([0]));
        self.align();
        fill(self);
        self.0[offset] =
            u16::try_from((self.0.len() - offset) * 2).expect("version block too long");
    }
    fn string(&mut self, name: &str, value: &str) {
        self.block(name, 1, (value.encode_utf16().count() + 1) as u16, |v| {
            v.0.extend(value.encode_utf16().chain([0]))
        });
    }
}
fn version(filename: &str, description: &str) -> Vec<u8> {
    let part = |n: &str| n.parse::<u16>().expect("numeric version") as u32;
    let high =
        (part(env!("CARGO_PKG_VERSION_MAJOR")) << 16) | part(env!("CARGO_PKG_VERSION_MINOR"));
    let low = part(env!("CARGO_PKG_VERSION_PATCH")) << 16;
    let label = concat!(env!("CARGO_PKG_VERSION"), ".0");
    let mut info = Resource::default();
    info.block("VS_VERSION_INFO", 0, 52, |v| {
        for d in [
            0xfeef04bd, 0x10000, high, low, high, low, 0x3f, 0, 0x40004, 1, 0, 0, 0,
        ] {
            v.0.extend([d as u16, (d >> 16) as u16]);
        }
        v.block("StringFileInfo", 1, 0, |v| {
            v.block("041604B0", 1, 0, |v| {
                for (name, value) in [
                    ("ProductName", "Pipa"),
                    ("FileDescription", description),
                    ("FileVersion", label),
                    ("ProductVersion", label),
                    ("OriginalFilename", filename),
                ] {
                    v.string(name, value)
                }
            })
        });
        v.block("VarFileInfo", 1, 0, |v| {
            v.block("Translation", 0, 4, |v| v.0.extend([0x416, 1200]))
        });
    });
    info.0.into_iter().flat_map(u16::to_le_bytes).collect()
}
fn main() -> Result<()> {
    let dir = std::env::args_os()
        .nth(1)
        .map(std::path::PathBuf::from)
        .expect("runtime directory");
    let mut metadata = version("Pipa.exe", "Assistente de voz para Windows");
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
            metadata = version("Pipa-Setup-x64.exe", "Instalação da Pipa");
            extra.push((10, 101, std::fs::read(remove)?));
        } else {
            metadata = version("Remover-Pipa.exe", "Desinstalação da Pipa");
            extra.push((10, 102, std::fs::read(data)?));
        }
    }
    unsafe {
        let update = BeginUpdateResourceW(&dest, false)?;
        let result = stamp(update, &metadata).and_then(|_| {
            extra
                .iter()
                .try_for_each(|(kind, index, data)| put(update, *kind, *index, data))
        });
        EndUpdateResourceW(update, result.is_err())?;
        result
    }
}
