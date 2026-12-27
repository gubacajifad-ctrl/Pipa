$ErrorActionPreference='Stop'
cargo test --manifest-path "$PSScriptRoot\..\native\Cargo.toml" --locked --release --lib art:: -- --include-ignored --nocapture
if($LASTEXITCODE){throw 'Falha nos testes dos quadros da Pipa'}
