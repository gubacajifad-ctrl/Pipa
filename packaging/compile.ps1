$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$output=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Pipa.Build\dist'
$null=New-Item -ItemType Directory -Force -Path $output
$zip=Join-Path $PWD 'dist\Pipa-Windows-x64.zip'
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try{
 if($archive.Entries.Count -ne 32 -or $archive.Entries.FullName -notcontains "Pipa.UI.dll" -or $archive.Entries.FullName -notcontains "pipa_core.dll" -or $archive.Entries.FullName -match '(^Dados/|\.\.|:|^/|\\)'){throw 'Pacote inesperado'}
 [IO.File]::WriteAllLines("$PWD\.cache\files.txt",[string[]]$archive.Entries.FullName)
}finally{$archive.Dispose()}
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common=@('/nologo','/optimize+','/target:winexe','/platform:x64','/win32icon:assets\Pipa.ico','/win32manifest:packaging\Installer.manifest','/r:System.IO.Compression.dll,System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll')
& $csc @common /define:REMOVE /out:.cache\uninstall.exe /resource:.cache\files.txt,files packaging\Installer.cs
if($LASTEXITCODE){throw 'Falha no desinstalador'}
$ico=[IO.File]::ReadAllBytes("$PWD\assets\Pipa.ico")
$offset=[BitConverter]::ToInt32($ico,18)
[IO.File]::WriteAllBytes("$PWD\.cache\fox.png",$ico[$offset..($ico.Length-1)])
& $csc @common "/out:$output\Pipa-Setup-x64.exe" /resource:.cache\fox.png,fox /resource:.cache\uninstall.exe,uninstall "/resource:$zip,payload" packaging\Installer.cs
if($LASTEXITCODE){throw 'Falha no instalador'}
Copy-Item "$output\Pipa-Setup-x64.exe" -Destination dist -Force
Copy-Item $zip -Destination $output -Force
