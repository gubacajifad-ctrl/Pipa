$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$zip=Join-Path $PSScriptRoot 'Pipa-Windows-x64.zip'
if((Get-FileHash $zip).Hash -ne '839ce99f6bcf970732c9d076de38c1ede6f53ca76c43dac591a63513463fecfa'){throw 'Use o ZIP da versão 1.0.0.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tmp=New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ([guid]::NewGuid().ToString('N')))
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common=@('/nologo','/optimize+','/target:winexe','/platform:x64','/win32icon:Pipa.ico','/win32manifest:Installer.manifest','/r:System.IO.Compression.dll,System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll')
try{
 $archive=[IO.Compression.ZipFile]::OpenRead($zip)
 try{[IO.File]::WriteAllLines("$tmp\files.txt",[string[]]$archive.Entries.FullName)}finally{$archive.Dispose()}
 & $csc @common /define:REMOVE "/out:$tmp\uninstall.exe" "/resource:$tmp\files.txt,files" Installer.cs
 if($LASTEXITCODE){throw 'Falha no desinstalador'}
 & $csc @common /out:Pipa-Setup-x64.exe "/resource:$tmp\uninstall.exe,uninstall" "/resource:$zip,payload" Installer.cs
 if($LASTEXITCODE){throw 'Falha no instalador'}
}finally{
 Remove-Item -LiteralPath "$tmp\files.txt","$tmp\uninstall.exe" -ErrorAction SilentlyContinue
 [IO.Directory]::Delete($tmp.FullName)
}
