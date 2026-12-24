param([switch]$Publish,[switch]$RestoreExisting)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$version='1.1.0'
$tag="v$version"
if($Publish -and (git status --porcelain)){throw 'O diretório do Git deve estar limpo.'}
& .\build.ps1
if((Get-Item dist\Pipa-Setup-x64.exe).VersionInfo.ProductVersion -notlike "$version*"){throw 'Versão inválida.'}
& .\tests\install.ps1 -RestoreExisting:$RestoreExisting
if(!$Publish){return}
$commit=git rev-parse HEAD
$repo='gubacajifad-ctrl/Pipa'
if((gh api "repos/$repo/commits/main" --jq .sha) -ne $commit){throw 'Envie o commit para main antes de publicar.'}
gh release create $tag dist\Pipa-Setup-x64.exe dist\Pipa-Windows-x64.zip dist\SHA256SUMS.txt --repo $repo --draft --target $commit --title "Pipa $version para Windows" --notes-file "docs/releases/$tag.md"
if($LASTEXITCODE){throw 'Falha no envio'}
$verify=Join-Path $env:LOCALAPPDATA ('Pipa.Build\release-'+[guid]::NewGuid().ToString('N'))
gh release download $tag --repo $repo --dir $verify
if($LASTEXITCODE){throw 'Falha ao baixar o rascunho'}
foreach($name in 'Pipa-Setup-x64.exe','Pipa-Windows-x64.zip','SHA256SUMS.txt'){
 if((Get-FileHash "dist\$name").Hash -ne (Get-FileHash "$verify\$name").Hash){throw "Arquivo inválido: $name"}
}
& .\tests\install.ps1 -Distribution $verify -RestoreExisting:$RestoreExisting
gh release edit $tag --repo $repo --draft=false --latest
if($LASTEXITCODE){throw 'Falha ao publicar'}
