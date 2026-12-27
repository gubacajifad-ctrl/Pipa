# Migração para Rust

A versão 1.2.0 combina janelas Win32 nativas e controles WPF no Windows x64. O executável Pipa.exe é compilado em Rust. Ele usa pipa_core.dll e hospeda Pipa.UI.dll no mesmo processo. Não publicar como versão inteiramente Rust.

## Componentes migrados nesta etapa

- O lançador chama o núcleo Rust para registrar a agenda, entregar notificações e processar os botões de adiar e concluir, sem iniciar o CLR. Abrir a janela da agenda ainda requer WPF. O teste de instalação afasta temporariamente a DLL da interface na cópia de teste e verifica o registro e a rejeição de uma ação inválida.
- O programa, instalador e desinstalador recebem os recursos de versão diretamente do pacote Cargo do núcleo. A compilação de metadados não usa mais AssemblyInfo.cs ou os recursos da DLL do WPF.

- O instalador e o desinstalador usam Win32 em Rust, com distribuição por usuário. O pacote instalado ainda contém o hospedeiro da interface WPF.
- O teste de quadros usa o digest da referência WPF. A medição em Rust cobre o desenho dos pixels, sem o custo do Canvas.
- O núcleo agent.rs monta as instruções, limita as ferramentas oferecidas à IA e seleciona os modelos principal e reserva. tasks.rs valida as propostas e gera a nova lista de tarefas. A interface persiste a lista e restaura o estado anterior em caso de falha.

## Revisões e recuperação

- 029be28 é a referência em C# da Pipa 1.2.0.
- 146af79 é a primeira integração do núcleo Rust com o programa e o instalador.
- Para reconstruir a referência sem mexer nas alterações atuais, use `git worktree add --detach ../Pipa-referencia 029be28` e execute build.ps1 nessa pasta. Feche o programa antes de instalar e mantenha uma cópia da pasta Dados. Não use reset no diretório em uso.
- O teste de instalação usa diretório e registro próprios. A restauração da agenda da instalação anterior é feita pelo parâmetro -RestoreExisting. Execute a partir do PowerShell 7 com a Pipa fechada.

## Fronteiras atuais

| Módulo nativo | O que está no Rust | O que permanece no hospedeiro .NET ou em dependências externas |
|---|---|---|
| main | Entrada, instância única, protocolo e seleção do serviço | PipaBridge liga o CLR à janela e ao worker de plugins |
| interface e speech | Recursos XAML e ícones incorporados, limites de arraste, janela Win32 do balão, texto, rolagem e seta | Temporizador de exibição, chat compacto, tela cheia e formulários WPF |
| chat e context | Respostas imediatas, cálculo decimal, perguntas curtas, classificação de memórias, limite do histórico e leitura protegida em lote | Normalização, isolamento por projeto, data e hora locais, cartões, cópia e links |
| settings | Validação do provedor, seleção dos modelos mantidos, duração, tamanho da fonte e intervalos de silêncio | Captura dos valores, perfis, permissões, serialização e apresentação |
| store/chat | Índice das conversas, títulos, leitura de metadados e exclusão | Seleção, ações de menu, chamadas ao modelo e apresentação |
| browser | Leitura de HTML, tabelas, links, resultados e trechos de pesquisa | HTTP da leitura leve, validação de endereços e permissões |
| art e pet | Quadro BGRA, janela Win32 da Fox, desenho com transparência, captura de mouse e tooltip | Gestos, temporizador do dispatcher e ilustrações internas |
| visual | Janela Win32, barra de endereço, controlador WebView2, perfil privado, filtros de recursos, navegação, suspensão e extração de conteúdo | Autorização de URLs, janela de leitura em texto e adaptação dos eventos ao chat |
| provider | Sessão WinHTTP, autenticação, transferência de JSON e áudio, descoberta de IDs e otimização da NVIDIA | Composição de solicitações, interpretação das respostas, seleção de modelos e contabilidade |
| audio | Comandos MCI, PCM, corte de silêncio, ganho e processo Whisper | Seleção do serviço, temporários e decodificação pelo Whisper externo |
| spoken | Interpretação de lembretes por voz, horários relativos, recorrência diária e resumo do dia | Transcrição de entrada, conversão da data local, confirmação e persistência |
| agenda e scheduler | Ocorrências, protocolo, agendador do Windows, notificações e alterações persistidas pelos botões | Formulário e sincronização da janela com a agenda |
| plan | Limite de etapas, repetições e verificação depois de entrada | Comunicação com o modelo, JSON, permissões, ferramentas e cancelamento |
| store | DPAPI por usuário, substituição de configurações, registros protegidos e paginação reversa | Serialização JSON, compatibilidade de perfis, formulários e apresentação |

A interface chama Rust no próprio processo. Não há serviço Rust residente no sono. A Fox usa UpdateLayeredWindow. O WPF ainda renderiza os controles do chat e os ícones internos. A lista temporária da agenda pode ser ordenada no lugar. Os identificadores de plano são exclusivos de cada pedido e são destruídos em finally. Os dados que a DPAPI devolve são emprestados durante a chamada, liberados em Drop e apagados antes da liberação quando contêm texto em claro.

## Validação por etapa

1. Na pasta native, execute cargo fmt --check, cargo clippy --locked --all-targets -- -D warnings e cargo test --locked.
2. Na raiz execute .\build.ps1 e .\tests\install.ps1 -RestoreExisting. Verifique os quatro grupos do aplicativo e os lançamentos do instalador e do ZIP. Mantenha a compatibilidade de leitura e escrita com a referência.
3. Execute .\build.ps1 -MeasureOnly com a sessão gráfica ativa e .\tests\frames.ps1. Para comparar revisões use o mesmo tests/Perf.cs e o mesmo perfil de teste em ambas. Não use os dados da conta.
4. Compare cenários equivalentes e registre regressões. Medições curtas de CPU são sensíveis à carga e à resolução do relógio. Não conclua ganho de memória privada a partir de uma queda no conjunto residente.

## Próximos blocos

- Medir repetidamente a Fox acordada e o retorno ao sono. Investigar a memória privada do WPF e as chamadas entre runtimes antes de ampliar a interface nativa.
- Cobrir a conversão de perfis de Config para Profile com testes de ida e volta. Separar o cliente de provedores, a pesquisa e o modelo de conversa das janelas.
- Migrar tarefas, permissões e integração com Windows em blocos independentes, preservando os fluxos de recusa, erro e cancelamento. Validar captura de voz com áudio real autorizado.
- Migrar janelas, gestos e acessibilidade com comparação visual em diferentes escalas. Remover o hospedeiro .NET apenas depois da equivalência.

O analisador Rust Anything identificou oito unidades. A análise automática não reconheceu as janelas XAML e não pode converter diretamente o perfil. O comando obligations . --check ainda registra sete impedimentos. Não marcar cobertura ausente como aprovada.
## Ferramentas de desenvolvimento

As ferramentas abaixo ficam fora do aplicativo. Nenhuma faz parte do instalador, do pacote portátil ou dos processos iniciados pela Fox. A configuração desta máquina fica na raiz do espaço de trabalho que contém Projeto. Não versionar os caminhos particulares.

| Ferramenta | Teste e limite |
|---|---|
| [RTK](https://github.com/rtk-ai/rtk) 1.4.0 | Binário Windows x64 verificado com o SHA-256 do release. O comando git diff 029be28 -- src passou de 26.501 para 22.627 caracteres na amostra. É volume de texto, não contagem de tokens faturados. Testado o protocolo PreToolUse com git status. O hook local precisa de confiança do usuário no Codex. Em PowerShell use a chamada explícita quando necessário. |
| [Context Mode](https://github.com/mksglu/context-mode/blob/main/docs/install/codex.md) 2.2.25 | Node 24.22.3, Git Bash portátil e MCP local. O diagnóstico passou para shell, índice, banco e servidor. D3 não passou, pois não há registro global do plugin e hooks. Indexação e consulta explícitas, sem interceptação automática. |
| [Serena](https://github.com/oraios/serena/blob/main/docs/02-usage/030_clients.md) 4ae5e87 | Servidor MCP em contexto Codex, projeto native, rust-analyzer 1.99.1. Localizou pipa_advance em src/art.rs. Não confundir a RAM do indexador de desenvolvimento com o processo da Pipa. |
| [Rust Anything](https://github.com/erkamyaman/rust-anything/blob/main/docs/install.md) 6.4.0 | Binário Windows x64 validado pelo SHA-256. CLI analyze e MCP analyze testados. O doctor consulta a configuração global de várias ferramentas e não reconhece o registro local do Codex. O resultado de obligations impede declarar a migração completa. |
| [BeautifulRust](https://github.com/morganlinton/BeautifulRust) 3557764 | Três skills locais, sem servidor externo. Verificador sem erros. A suíte inicial falhou em um teste de localização de erro em Markdown. Normalização dos separadores Windows no verificador local, depois 62 de 62 testes aprovados. |
| [C2Rust](https://github.com/immunant/c2rust#installation) 0e4dd74 | Código e metadados de 16 pacotes conferidos. O procedimento documentado requer LLVM, Clang e toolchain específica. Sem WSL nesta máquina e sem fonte C versionada. Não houve instalação do transpiler, tradução ou teste de conversão. Não usar em C#, XAML ou binários. |

Teste conjunto por stdio MCP com o projeto real. Rust Anything produziu um relatório de 17.436 caracteres. Serena recuperou a posição do símbolo de animação. Context Mode indexou esses dados e o resumo git do RTK. A consulta devolveu 2.125 caracteres e encontrou o símbolo e a agenda. É uma consulta dirigida, não uma representação sem perdas do relatório.

## Reversão das ferramentas

Na máquina de desenvolvimento, remover apenas os blocos context_mode, serena e rust_anything do config.toml do espaço de trabalho. Remover apenas a entrada rtk hook codex de hooks.json e a referência de RTK.md no AGENTS.md do mesmo espaço. Remover do PATH do usuário apenas a entrada Pipa.Dev\bin. Os executáveis e os relatórios ficam em %LOCALAPPDATA%\Pipa.Dev. As skills locais ficam em ~/.agents/skills. O arquivo beautiful-windows.patch registra a adaptação no verificador da cópia local do BeautifulRust.

## Medições anteriores à migração do executável e das notificações

[Dados brutos](benchmark-rust.csv). Duas execuções de cada versão com perfil sintético sem provedor ativo, em ordem C#, híbrida, híbrida e C#. Cada linha mostra a média simples de duas execuções, original à esquerda e híbrida à direita. CPU em percentual de um núcleo lógico. O teste começa com a Fox dormindo, acorda a Fox, deixa dormir novamente e fecha a tela cheia após carregar 60 mensagens.

| Estado | Residente (MiB) | Privada (MiB) | CPU (%) |
|---|---:|---:|---:|
| sleep | 11.07 → 11.05 | 51.27 → 52.33 | 0.73 → 0.39 |
| awake | 14.62 → 14.61 | 50.98 → 52.08 | 0.61 → 1.27 |
| sleepAgain | 12.60 → 12.55 | 51.31 → 52.41 | 0.84 → 0.36 |
| afterStudio | 82.47 → 6.75 | 92.37 → 94.16 | 0.52 → 0.23 |

O teste de quadros validou a mesma sequência de pixels em 9.600 combinações. Cada execução mede a mediana de nove passagens, sem medir o hash durante a cronometragem. C# obteve 51,879 e 51,115 ms. Rust com apresentação WPF obteve 30,904 e 31,171 ms. Essa comparação mede desenho em lote, não latência do provedor ou taxa de quadros visível.

Após sair da tela cheia, a versão híbrida antecipa a devolução de páginas ao Windows com EmptyWorkingSet. Isso altera a memória residente. A privada continua alta. A medição inclui o CLR e o WPF, não os processos externos de desenvolvimento. Não extrapole duas amostras para outras máquinas.

Para repetir a segunda metade da sequência, gere a referência em .cache/reference120 com git archive do commit 029be28, copie o tests/Perf.cs atual nessa cópia, compile ambas com -MeasureOnly e execute tests/repeat.ps1. A referência precisa usar o mesmo perfil para não ler conversas reais.
