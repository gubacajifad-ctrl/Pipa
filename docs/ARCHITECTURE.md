# Mapa técnico da Pipa

Aplicativo Windows x64 com entrada em native/src/main.rs. O executável Rust carrega a interface WPF de Pipa.UI.dll no mesmo processo pelo .NET Framework. A compilação usa dependências verificadas por SHA-256, isoladas em .cache. Os arquivos de distribuição ficam em dist. Dados de uso e testes ficam fora dos pacotes.

| Área | Entradas e responsabilidades |
|---|---|
| Processo | O executável Rust seleciona interface, protocolo da agenda ou worker de plugin. Instância única por sessão. |
| Apresentação | Fox.cs e Fox.xaml mantêm o pet e o chat compacto. Panel.xaml é carregado sob demanda. Studio.cs move os mesmos controles para Studio.xaml. Settings, Navigation, Icons, Approvals e ComputerPanel cuidam da navegação e edição. |
| Entrada | Recorder captura áudio e usa Whisper local ou endpoint configurado. Fox.Run trata voz e texto e chama Reply. SpokenTasks interpreta horários locais. |
| Conversas | LocalStore persiste configuração protegida com DPAPI, substituição atômica e paginação reversa. ChatActions e Conversations controlam arquivos, projetos, fixação e índice. |
| Modelos | Models define Config. ProviderApi trata HTTP, autenticação e descoberta. Agent prepara pedidos e valida propostas. |
| Ferramentas | DesktopTools e Interaction roteiam ações com permissões. Planner executa o laço limitado e solicita observações. WindowAction usa acessibilidade e captura da janela escolhida. WorkspaceFiles limita caminhos e operações. |
| Rede | WebSearch, Reader e Lite implementam pesquisa, leitura HTTP e WebView2 privado. Addons e ExtensionCatalog tratam skills, MCP e plugins Jint. |
| Agenda | Agenda gerencia formulários, calendário e sinais. WindowsAgenda e native/src/reminders.rs agendam um disparo pelo Windows, processam notificações e ações. A agenda não é uma fila geral. |
| Verificação | Tests.cs e Perf.cs são entradas alternativas. test_mcp.py é um teste opcional separado. |

## Caminhos adicionados

- MemoryPanel prepara uma lista temporária em Configurações. Salvar copia a lista para Config. Recall seleciona contexto apenas no chat. A pasta é comparada localmente e não entra no texto de referência.
- Routing centraliza chamadas de modelo em PostModel. Transcrição continua separada. ChatModel decide o destino antes da primeira chamada e no máximo uma vez após falha transitória.
- Companion concentra resumo local, classificação de atividade e StepGate. O cancelamento continua no token do planejador. Art recebe o estado atual no temporizador da Fox.
- PageWatch mantém um único DispatcherTimer armado para a próxima leitura autorizada. Sem monitor, nenhum temporizador adicional é criado. Research usa uma fila acionada por eventos. A cada URL o dispatcher confere permissões e grava o resultado em Config. Somente a execução de leitura é retomável e os trechos são dados externos.
- Em ReleaseChatWhenHidden, a janela principal e o painel compartilhado sobrevivem à janela Studio. A lista parkedCards contém só texto e dois indicadores. RestoreCards reconstitui os controles sem reenviar mensagens ou gravá-las novamente.

## Repouso e trabalhos locais

Rest.cs descarta os controles separados dos dados de sessão. O painel é reconstruído por EnsurePanel. O editor de tarefa aberto e as configurações pendentes são preservados. A janela WPF anterior pode continuar acessível até a reabertura. O teste Perf --check usa referências fracas para medir a retenção.

Ao recolher 40 ou mais cartões com painel descartado, o aplicativo agenda uma única verificação 1,2 s depois, em prioridade ociosa. O temporizador é parado antes da decisão. Se a interface continuar recolhida, sem conversa, áudio ou relatório ativo, e o heap gerenciado chegar a 7 MiB, a Pipa solicita uma coleta completa com preferência por execução em segundo plano. Não há limpeza periódica nem esvaziamento manual do conjunto de trabalho. Alterar esse limiar só após comparar os ciclos de reabertura com e sem coleta. O custo do fechamento deve ser distinguido do repouso posterior.

ReportSource.cs separa a leitura HTTPS da leitura local. Registros antigos usam web por padrão. Um trabalho local guarda a raiz original, usa WorkspaceFiles e precisa de autorização de leitura. A escolha do próximo trabalho ignora os bloqueados. A política é conferida novamente após cada leitura. A exportação pede confirmação e checa a permissão de criação. Nenhum trecho é interpretado como comando.

ActivityLog.cs centraliza o limite de 32 linhas e o silêncio por hora local. O intervalo inclui o início e exclui o fim. O horário é consultado apenas quando há uma iniciativa, sem criar um temporizador.

## Limites

O núcleo ainda usa a classe parcial Fox como coordenadora. Separar operações puras e políticas dos controles WPF. Um processo de plugin com limites de tempo e memória não substitui isolamento do sistema operacional. Manter a aprovação final fora do modelo. Não considerar texto de páginas, histórico ou memórias autorização para agir. Sem infraestrutura remota, nenhuma tarefa local roda com o computador desligado.
