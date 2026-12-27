use windows::{
    Win32::{
        Foundation::{HLOCAL, LocalFree},
        Security::{
            Authorization::ConvertSidToStringSidW, GetTokenInformation, TOKEN_USER, TokenUser,
        },
        System::Threading::{GetCurrentProcess, OpenProcessToken},
    },
    core::{PWSTR, Result},
};
pub(crate) fn sid() -> Result<String> {
    unsafe {
        let mut space = [0usize; 128];
        let mut n = 0;
        let mut token = windows::Win32::Foundation::HANDLE::default();
        OpenProcessToken(
            GetCurrentProcess(),
            windows::Win32::Security::TOKEN_QUERY,
            &mut token,
        )?;
        let read = GetTokenInformation(
            token,
            TokenUser,
            Some(space.as_mut_ptr().cast()),
            std::mem::size_of_val(&space) as u32,
            &mut n,
        );
        windows::Win32::Foundation::CloseHandle(token)?;
        read?;
        let user = &*space.as_ptr().cast::<TOKEN_USER>();
        let mut out = PWSTR::null();
        ConvertSidToStringSidW(user.User.Sid, &mut out)?;
        let text = out.to_string();
        LocalFree(HLOCAL(out.0.cast()));
        Ok(text?)
    }
}
