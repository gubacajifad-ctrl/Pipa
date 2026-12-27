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
$release=Join-Path $PWD 'native\target\release'
& cargo build --manifest-path packaging/Cargo.toml --locked --target-dir native/target --release
if($LASTEXITCODE){throw 'Falha no instalador Rust'}
$remove=Join-Path $PWD '.cache\uninstall.exe'
$setup=Join-Path $PWD '.cache\Pipa-Setup-x64.exe'
Copy-Item "$release\pipa_setup.exe" -Destination $remove -Force
& "$release\brand.exe" .cache\runtime $remove packaging\Installer.manifest .cache\files.txt
if($LASTEXITCODE){throw 'Falha no desinstalador'}
Copy-Item "$release\pipa_setup.exe" -Destination $setup -Force
& "$release\brand.exe" .cache\runtime $setup packaging\Installer.manifest $zip $remove
if($LASTEXITCODE){throw 'Falha ao incorporar o pacote'}
$payload=[IO.File]::OpenRead($zip)
try{
 $stream=[IO.File]::Open($setup,[IO.FileMode]::Append)
 try{$payload.CopyTo($stream)}finally{$stream.Dispose()}
}finally{$payload.Dispose()}
Copy-Item $setup -Destination $output -Force
Copy-Item $setup -Destination dist -Force
Copy-Item $zip -Destination $output -Force

