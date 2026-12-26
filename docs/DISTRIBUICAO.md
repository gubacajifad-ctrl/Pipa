# Como gerar uma versão da Pipa

Para instalar o aplicativo, use os [arquivos publicados](https://github.com/gubacajifad-ctrl/Pipa/releases/latest). Os comandos a seguir são para quem mantém o projeto.

## Ambiente

- Rust x64 com Cargo (edição 2024, testado com Rust 1.99.1 no alvo x86_64-pc-windows-gnu). O build inclui pipa_core.dll junto ao Pipa.exe. O usuário final não precisa do Rust.
- Windows 10 ou 11 x64, PowerShell 7 e .NET Framework 4.8 com compilador C# e metadados do Windows.
- Git e GitHub CLI autenticado com permissão de publicação para enviar uma versão.
- Sessão gráfica do Windows para os testes WPF. Prefira um perfil de testes limpo. Feche a Pipa antes do teste de instalação.

## Compilação

Execute `./build.ps1` na raiz. Na primeira execução o script baixa o ZIP da versão 1.0.0 como fonte das bibliotecas, licenças e modelo de voz. Ele valida o SHA-256 antes de extrair os arquivos. Não remova esse ZIP do GitHub enquanto o build depender dele.

O código atual substitui o executável do pacote base. O manifesto limita a distribuição aos arquivos previstos. O instalador é compilado com Windows Forms, a mesma versão do .NET e os mesmos arquivos do ZIP. A pasta `dist` contém o instalador, a edição portátil e as somas SHA-256. O teste executa a compilação local em `%LOCALAPPDATA%\Pipa.Build\dist`. Os temporários não entram no Git.

## Validação e publicação

1. Atualize a versão em `src/AssemblyInfo.cs`, `packaging/Installer.cs` e `packaging/release.ps1`. Adicione as notas em `docs/releases`.
2. Execute `./packaging/release.ps1` para compilar, validar a interface e testar instalação, atualização e remoção. A rotina usa o diretório Pipa.InstallTest, atalhos de teste e uma chave própria de registro. A agenda usa o registro real do perfil. Se já existir uma instalação local fechada, use `-RestoreExisting` para restaurar a integração da agenda ao terminar.
3. Revise as alterações, envie o commit para main e execute `./packaging/release.ps1 -Publish`. A publicação exige um repositório limpo, cria um rascunho, baixa os arquivos, compara os hashes e repete os testes. Apenas depois torna a versão pública.

O teste de interface usa `--check-ui` para confirmar a renderização da raposa, do chat pequeno e da tela cheia. O teste automatizado do instalador usa `--self-test`. Revise também o fluxo visual em uma sessão normal antes da publicação. A assinatura digital exige um certificado de distribuição e não está configurada.
