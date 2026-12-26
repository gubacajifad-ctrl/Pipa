# Compares pixel buffers through the same WPF icon surface on both revisions.
param([string]$Reference='029be28')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$dir=Join-Path $root '.cache\frames'
$null=New-Item -ItemType Directory -Force -Path $dir
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
git -C $root show "$Reference^{commit}:src/UI/Art.cs" | Set-Content "$dir\original.cs" -Encoding utf8BOM
if($LASTEXITCODE){throw 'Revisão não encontrada'}
Copy-Item "$root\native\target\release\pipa_core.dll","$root\.cache\runtime\WebView2Loader.dll" $dir -Force
foreach($variant in 'original','current'){
 $art=if($variant -eq 'original'){"$dir\original.cs"}else{"$root\src\UI\Art.cs"}
 & "$framework\csc.exe" /nologo /optimize+ /target:exe /platform:x64 /lib:"$framework\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:$dir\$variant.exe" "$PSScriptRoot\Frames.cs" $art
 if($LASTEXITCODE){throw 'Compilação do teste'}
}
foreach($variant in 'original','current','current','original'){
 $result=& "$dir\$variant.exe"
 if($LASTEXITCODE){throw "Erro de paridade em $variant"}
 "$variant $result"
}
