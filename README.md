# Pipa para Windows

[Baixar o instalador da Pipa para Windows x64](https://github.com/gubacajifad-ctrl/Pipa/releases/download/v1.0.0/Pipa-Setup-x64.exe)

Feche a Pipa antes de atualizar. Abra o instalador e clique em **Instalar**. O instalador inclui o reconhecimento de voz local e oferece um atalho na Área de Trabalho. Destinado ao Windows 10 ou 11 x64 com .NET Framework 4.8. O executável não tem assinatura digital. A integridade do pacote foi conferida, mas o Windows cancelou a abertura no ambiente de teste e a instalação ainda não foi validada de ponta a ponta.

Para recompilar o instalador, coloque o ZIP da versão 1.0.0 ao lado de `installer.ps1` e execute esse script no PowerShell.

## Versão portátil

Baixe o ZIP na [versão para Windows x64](https://github.com/gubacajifad-ctrl/Pipa/releases/latest), extraia todos os arquivos para uma pasta com permissão de escrita e abra **Pipa.exe**. Mantenha as DLLs e a pasta voz junto do programa. A pasta Dados é criada localmente. Configure seu próprio provedor em Configurações.

Para compilar, extraia o pacote em `%LOCALAPPDATA%\Programs\Pipa`, feche o aplicativo e execute `.\build.ps1` no PowerShell na pasta do código. O script usa as bibliotecas do pacote, testa e atualiza a instalação local.

## Controles

 Clique duas vezes na raposa para abrir a tela cheia ou pressione F11 com foco no chat. Um clique na raposa inicia ou encerra a gravação após o intervalo de clique duplo do Windows. Arraste para mover. Use o botão direito na raposa para abrir ou recolher o chat pequeno. Esc também recolhe o chat. Esc ou F11 restaura a raposa.

## Recursos da atualização incremental

- **Configurações → Preferências → Memórias por assunto**. Adicione uma nota, escolha o escopo e salve as configurações. Para enviar notas pertinentes ao provedor, ative Usar notas relevantes no chat. Clique em um resultado para editar ou excluir. O campo de preferências anterior é independente.
- **Configurações → Modelos**. Escolha um modelo leve e um reserva entre os salvos no provedor ativo. Salve o roteamento. O consumo mostrado depende das respostas da API e considera apenas a sessão atual.
- **Configurações → Aparência e voz → Balão da raposa**. O resumo de abertura e Não perturbe são opcionais. Peça “O que tenho hoje?” para um resumo local. O modo silencioso preserva os alertas do Windows e as respostas pedidas.
- **Silêncio diário**. Em Aparência e voz, defina início e fim em HH:mm. Por exemplo, 22:00 até 07:30 atravessa a madrugada. Deixe os dois vazios para desligar. Não perturbe tem precedência sobre o horário. A fila continua trabalhando.
- **Minhas tarefas → Relatórios em segundo plano**. Use um título e até cinco páginas públicas ou marque Usar arquivos do projeto e informe caminhos relativos como notas.txt ou estudos/resumo.md. O relatório reúne os primeiros 1.600 caracteres por fonte. Os trechos são guardados na configuração protegida e podem ser exportados em texto simples após confirmação. Prioridade alta vale na próxima seleção de fonte. Pausar preserva trechos já lidos. Cancelar encerra o registro.
- **Minhas tarefas → Acompanhar uma página**. Acompanhe uma página pública direta por vez, a cada 15 a 1440 minutos com a Pipa aberta. A comparação considera o texto que o leitor extrai, limitado a 24 mil caracteres. Sites dinâmicos podem não funcionar. Nenhuma página é enviada à IA pela fila ou pelo monitor.
- Fila e monitor requerem Agir. Use Permitir para navegação se a fonte for web, ou para leitura se for um arquivo do projeto. Trocar de pasta suspende leituras locais do projeto anterior. A fila não precisa de acesso completo. Ao fechar a Pipa as leituras param. Na reabertura são reavaliadas. Durante um plano de ações, Pausar aguarda o fim da etapa atual e o limite de quatro minutos continua correndo.
- **Configurações → Preferências → Atividade recente**. Consulte os últimos 32 eventos ou limpe o registro com confirmação. Isso não remove os relatórios nem as tarefas salvas.

## Organização

- `Program.cs` inicia uma única instância por sessão do Windows.
- `Fox.cs` e `Fox.xaml` coordenam a janela compacta e as conversas. Panel.xaml é carregado no primeiro uso. `Art.cs` desenha a raposa.
- `Studio.cs` e `Studio.xaml` apresentam os mesmos controles de histórico, tarefas e configurações na tela cheia.
- `LocalStore.cs` grava configurações e tarefas com substituição atômica e registra mensagens protegidas pelo Windows. `Models.cs` define os dados.
- `ProviderApi.cs` trata autenticação, descoberta e requisições HTTP. `Recorder.cs` grava e prepara áudio e executa o Whisper local.
- `Tests.cs` tem entrada própria e não integra o executável de produção.

## Persona e chat compacto

Na tela cheia, em Configurações → Persona, escreva o estilo e o papel da Pipa e salve. O campo acompanha o chat com o modelo. Consultas locais e dados diretos têm formato próprio. O painel compacto mantém o chat e a troca de modelo. Use F11 na barra para acessar configurações e agenda.

## Mensagens e pesquisa

No modo Agir, com a permissão de pesquisa, perguntas como “qual a temperatura em SJP MA”, “vai chover amanhã em São Paulo SP?” e “qual a cotação do dólar hoje?” usam o leitor HTTP interno. A sigla SJP MA corresponde a São João dos Patos, Maranhão. A previsão usa Open-Meteo e as cotações de dólar, euro e bitcoin em reais usam AwesomeAPI. As respostas mostram data e fonte. Perguntas de notícias e buscas explícitas trazem resultados com links. Não há navegador visual em segundo plano para essas consultas.

Passe o mouse sobre a mensagem ou use Tab para revelar o botão de copiar no canto inferior direito. Ele copia o texto da mensagem sem o nome da Pipa.

Use + → Pesquisar na web ou escreva “Pesquise sobre energia solar”. Para pedir uma síntese, diga “Pesquise e resuma energia solar”. As pesquisas continuam sujeitas às permissões configuradas. Os links HTTPS públicos das respostas abrem o navegador da Pipa. No modo Texto, os resultados exibem domínio, título e trecho. Google, Bing e DuckDuckGo podem mudar o formato das páginas ou bloquear consultas automatizadas.

## Dados e privacidade

A proteção DPAPI é vinculada à conta do Windows. Não protege contra programas executados pela mesma conta. A posição da janela fica em texto simples. O áudio é temporário e pode ficar no disco se o processo for encerrado abruptamente. Um servidor de voz personalizado recebe a gravação. O provedor de conversa recebe as mensagens necessárias à resposta, inclusive o contexto recente da sessão. Use apenas servidores confiáveis.

Nova conversa reinicia o contexto enviado à IA. Histórico permite buscar por título e retomar conversas. Cada novo chat salvo fica em um arquivo separado em Dados/PipaFox.chats, com mensagens protegidas pela conta do Windows. A primeira mensagem serve de título. Recentes mostra até cinco chats, com prioridade para os fixados. Passe o mouse ou use Tab para acessar Renomear, Fixar, Mover para projeto e Excluir. As informações de organização são protegidas pela conta do Windows. A exclusão exige confirmação. Mover um chat o associa a um projeto sem alterar a pasta autorizada para o agente. Ao reabrir uma conversa, até 20 mensagens podem voltar ao contexto do chat comum. O arquivo único das versões antigas aparece como Conversas anteriores e não é enviado automaticamente ao modelo. A lista de modelos pode conter modelos sem suporte ao chat. Ações propostas pela IA exigem confirmação.

## Desenvolvimento

A compilação usa as DLLs e a pasta voz da instalação em %LOCALAPPDATA%\Programs\Pipa. Com a Pipa fechada, execute `build.ps1` no PowerShell em um ambiente que permita scripts. O script usa o compilador do .NET Framework do Windows, executa testes com arquivos isolados e compila o programa de produção. Os testes usam um servidor local simulado e não exigem credenciais reais. Para validar a voz, use o executável de testes com `--test arquivo.wav` e um exemplo mono PCM 16 kHz, 16 bits contendo “comprar café”.

O repositório Superpowers foi usado como referência de desenvolvimento e não é uma dependência de execução.

## Agenda e aprovações

Em Minhas tarefas, selecione o dia no calendário e clique em Nova tarefa. Dê um título, escreva a categoria e defina o horário local se desejar. A repetição diária começa na data escolhida. Marcar uma ocorrência mantém as demais pendentes. Editar a rotina altera a série inteira. Tarefas antigas sem data continuam visíveis. A criação manual funciona antes da configuração da IA.

Preferências da agenda permite escolher o horário padrão, ocultar tarefas concluídas e habilitar lembretes. Com uma sessão iniciada, o Windows pode exibir o título da tarefa na Central de Notificações mesmo com a Pipa fechada. Permita notificações da Pipa nas configurações do Windows. O modo Não incomodar pode ocultar o aviso. Clicar no corpo abre a agenda. Adiar posterga o aviso em dez minutos. Concluir afeta a ocorrência indicada. Os botões expiram após 48 horas. Uma edição da tarefa invalida o aviso anterior. Os horários usam a hora local e têm precisão de um minuto. O computador desligado ou suspenso não recebe avisos em tempo real.

A agenda é parte do executável instalado em %LOCALAPPDATA%\Programs\Pipa. NativeAgenda.cs registra o protocolo de notificação e programa um único disparo na sessão da conta do Windows. Cada alteração recalcula o próximo horário. Quando chega a hora, Pipa.exe --agenda-deliver envia os avisos pelo WinRT e programa apenas o próximo horário pendente. Sem tarefas futuras, remove o agendamento. Não fica nenhum monitor ativo com a Pipa fechada.

Para restaurar a integração, feche a Pipa e execute Pipa.exe --agenda-init na pasta de instalação. O atalho em Pipa-Desktop abre essa versão. A pasta Dados da instalação guarda a agenda, as configurações e os chats ativos. O computador precisa estar ligado e com a sessão iniciada para avisos pontuais.

Para ditar, configure a IA, habilite o microfone e a criação de tarefas e escolha um perfil de aprovação no chat. Clique na raposa, fale e clique novamente. Experimente “Me lembre de tomar água todos os dias às oito da manhã”, “Crie uma tarefa para amanhã às 15:30, ligar para a Ana” ou “Me avise daqui a vinte minutos para desligar o forno”. Revise a proposta antes de aplicar. Pedidos que não forem reconhecidos pela interpretação local podem ser enviados ao modelo configurado.

Em Computador, Solicitar aprovação pede confirmação por ação. Aprovar por mim libera buscas e Wikipédia. Acesso completo autoriza ações dentro dos limites configurados após confirmação do perfil. Bloqueios individuais são preservados. O perfil de aprovação é salvo imediatamente. Para ajustes avançados, use Salvar configurações.

## Agente de tarefas

No chat, use + para conversar ou planejar sem executar. Escolha um perfil de aprovação para voltar ao modo Agir. O modo inicial é Agir com revisão de propostas. Use “Divida em etapas a preparação de uma apresentação e crie tarefas”. O agente recebe uma proposta estruturada, valida permissões e títulos, solicita revisão e aplica o lote escolhido em uma única gravação. Em caso de falha na gravação, restaura a lista em memória. Os resumos sem títulos compartilham o registro local de 32 eventos.

- `/pendentes` consulta a lista local sem mandá-la à IA.
- Clique no círculo ao lado do título para concluir a tarefa ou reabri-la.
- As ferramentas de computador seguem regras próprias, descritas abaixo. A lista completa de tarefas não é incluída no pedido do agente.
- `Agent.cs` separa proposta, validação, revisão e gravação. Por padrão, usa JSON no chat. Chamadas nativas são opcionais para APIs compatíveis com tool_calls. O suporte varia por modelo.
- Em Preferências, a preferência escrita pelo usuário é enviada ao provedor apenas se ativada. O estilo das respostas é enviado normalmente. Desativar o histórico não apaga registros anteriores, tarefas ou atividade, nem impede contexto durante a sessão.

## Referências de projeto

- [OpenCode • modos de agente](https://github.com/anomalyco/opencode/blob/dev/services/site/src/docs/content/agents.mdx) e [permissões](https://opencode.ai/docs/permissions/).
- [Hermes • memória](https://github.com/NousResearch/hermes-agent/blob/main/apps/docs/content/en/user-guide/features/memory.md).
- [DeepSeek • chamadas de ferramentas](https://api-docs.deepseek.com/guides/tool_calls/).

Consulte [Desempenho](Desempenho.md) para as medições do modo de repouso.

## Computador

Abra Configurações → Computador → Opções avançadas. Selecione uma pasta local dedicada, cadastre os aplicativos adicionais, defina as permissões e salve. A configuração e a chave da IA continuam sendo um pré-requisito do aplicativo. O perfil inicial pede autorização em cada solicitação. No modo Conversar ou Planejar, os comandos do computador não executam ações.

| Exemplo | Comportamento |
|---|---|
| Abra a calculadora | Inicia um aplicativo cadastrado, sem argumentos. |
| /abrir notepad++ | Abre o programa cadastrado pelo nome do arquivo sem .exe. |
| Pesquise sobre astronomia | Consulta o buscador escolhido dentro da Pipa e mostra fontes clicáveis no chat. |
| /wiki raposa | Retorna até cinco títulos e endereços da Wikipédia em português. |
| /listar | Lista até 50 itens. Aceita uma subpasta. |
| /pasta Estudos | Cria uma pasta local. |
| /criar Estudos/notas.txt &#124; Introdução | Cria sem substituir arquivos existentes. |
| /ler Estudos/notas.txt | Mostra até 6.000 caracteres no chat atual. |
| /anexar Estudos/notas.txt &#124; Mais uma linha | Adiciona texto a arquivo UTF-8 de até 1 MB. |
| /copiar Estudos/notas.txt &#124; copia.txt | Copia até 100 MB, sem trocar extensão nem substituir destinos. |
| /mover copia.txt &#124; resumo.txt | Move ou renomeia dentro da pasta selecionada. |

Texto limitado a TXT, Markdown, CSV e LOG. Cópia e movimentação também aceitam PDF, imagens comuns, DOCX, XLSX, PPTX, MP3 e MP4. Não há ação de exclusão. Trabalhe com uma pasta confiável, sem links, não compartilhada com processos que alteram sua estrutura. A verificação de caminhos não substitui o isolamento do Windows. Os programas abertos usam os privilégios da sua conta e podem ter acesso além dessa pasta.

Permitir dispensa confirmação também em comandos transcritos por voz. Deixe Perguntar para operações sensíveis. O registro de atividade guarda nome da ação e resultado, sem os argumentos. Os comandos reconhecidos localmente e seus resultados são transitórios no chat. O mecanismo de pesquisa recebe a consulta. Se uma frase em linguagem livre não corresponder à sintaxe de um comando, será tratada como conversa com o provedor. Use os comandos com barra para evitar ambiguidade. O servidor de voz opcional recebe a gravação quando configurado.

### Arquitetura e extensão

A [arquitetura do DeepSeek Harness](https://github.com/deepseek-ai/deepseek-harness/blob/master/docs/architecture.md) e o [registro de ferramentas](https://github.com/deepseek-ai/deepseek-harness/blob/master/packages/core/tools/README.md) orientaram a separação de descoberta, política e execução. A Pipa usa módulos C# compilados. Não carrega código de terceiros a partir do chat. Para acrescentar uma operação, registre um DesktopTool em DesktopTools.All com ID estável, descrição, exemplo, sintaxe e função. Defina seu escopo no dispatcher e seus testes. ComputerPanel.cs gera as linhas de permissão a partir do registro. WorkspaceFiles.cs concentra o acesso local. LocalStore.Page percorre apenas o trecho solicitado do histórico.

O teste --test inclui execução de um aplicativo de teste sem argumentos e casos de arquivo isolados. --wiki-test consulta a rede separadamente. O mecanismo de aprovação e as ações locais não executam instruções contidas nas respostas do modelo.

## Janela, voz e navegação

Use a versão x64 com o Runtime do Edge WebView2 instalado. Mantenha HtmlAgilityPack.dll (1.13.2) e as três DLLs do WebView2 junto do executável. A pasta Interface contém renderizações com dados de teste. As configurações ficam na barra lateral da tela cheia.

Selecione o perfil de aprovação e salve as permissões em Computador. Cada ação nova começa em Perguntar. Use + para selecionar a janela ou escolha quando solicitado. Clique na raposa para começar e outra vez para enviar. Também é possível usar Falar ou escrever no chat.

- “O que você está vendo na minha tela?” envia uma imagem da janela escolhida ao provedor ativo. Escolha um modelo de visão compatível com image_url em chat/completions. Confira o conteúdo da janela antes de autorizar. A Pipa não grava a imagem no histórico. O provedor pode processar dados visíveis, inclusive dados pessoais.
- “Clique no botão Salvar” usa o nome acessível de um controle único e visível. “Digite bom dia” usa o campo de edição em foco. O Windows pode impedir a ativação. Ações do mouse e do teclado podem ter efeitos fora da pasta do projeto. Prefira Perguntar para ambas. A janela selecionada continua vinculada durante a sessão até a troca ou fechamento.
- “Pesquise e resuma energia solar” lê a busca e até dois resultados no leitor integrado. “Leia o site example.org” abre uma página diretamente. Use Parar pesquisa para interromper. O envio dos trechos ao modelo tem permissão própria. Sites que exigem login, cookies ou verificação humana podem não funcionar. A filtragem de URLs não garante isolamento da rede local.
- No modo direto, os pedidos de ação são reconhecidos por padrões em português, sem exigir barra. Com o planejamento em etapas desligado, cada mensagem executa no máximo uma ferramenta de computador. Frases não reconhecidas podem ir ao chat. Não dite segredos. O Histórico pode ser filtrado por projeto. As conexões de IA ficam em Provedores. Servidor gerencia conexões OpenCode, com teste de versão e abertura no navegador. Em Extensões, Habilidades permite importar instruções Markdown, editar e ativar ou desativar atalhos. Plugins instala pacotes locais da Pipa e consulta o inventário do OpenCode. Ferramentas mostra as permissões locais. A aba MCP permite descobrir, instalar e executar ferramentas.

Os testes opcionais de Tests.cs incluem --window-test (usa uma janela de teste em primeiro plano e movimenta o cursor), --reader-test search (acessa example.org e Bing), --speech-actions (cinco arquivos fala-pipa0.wav a fala-pipa4.wav para abrir aplicativo, analisar janela, pesquisar e resumir, clicar e digitar) e --studio-test render (imagens da interface).

## Agir em etapas

Em Computador, selecione o perfil de aprovação e em Opções avançadas marque **Planejar e executar em etapas no modo Agir**, revise as permissões e salve. A ativação é opcional, pois o provedor passa a receber o texto de cada objetivo, inclusive transcrições que antes podiam ser interpretadas localmente. O chat e a voz usam o mesmo planejador. Os comandos iniciados por barra continuam disponíveis para ferramentas locais e arquivos.

Para experimentar, escolha uma janela de edição pelo botão +, deixe o cursor em um campo vazio e peça “Quero uma saudação escrita nesse campo. Use Olá, Pipa e confira se ficou certo”. Escolha uma janela sem dados privados. Use um modelo capaz de seguir instruções JSON. Para observações, o modelo de visão ou o principal deve aceitar imagens em chat/completions e devolver uma decisão em JSON. A imagem pode conter informações pessoais. A Pipa manda apenas a imagem da observação atual e limita o texto das etapas anteriores. Com o histórico ativado, o pedido e a resposta final do planejador ficam salvos. Imagens e etapas intermediárias não entram no histórico.

Planner.cs aceita decisões de uma etapa por vez para observar, clicar, digitar, abrir aplicativos cadastrados, pesquisar, seguir links, revisar tarefas e finalizar. As respostas do modelo passam por validação local. As permissões da ferramenta continuam valendo. Bloquear a visão impede a verificação visual automática. Quando autorizada, essa verificação também conta no limite de 12 etapas. O aplicativo pode pedir confirmação adicional para texto derivado de páginas, navegação após observações e botões sensíveis. As verificações não identificam todos os riscos. Mantenha Perguntar em janelas com ações importantes. A janela de destino é escolhida pelo usuário, inclusive ao trocar de aplicativo. Os controles precisam expor nomes acessíveis únicos ao Windows.

Cada pedido tem um orçamento de quatro minutos. Clique em Parar na barra flutuante. O cancelamento é cooperativo, não desfaz ações, e diálogos ou chamadas do Windows em curso podem precisar terminar. Em caso de erro, confirme o estado real da janela antes de repetir. O modelo pode errar ao interpretar pedidos, páginas e imagens.

## Navegador da Pipa

Abra pelo botão + do chat em tela cheia. O modo Texto lê HTML de até 1 MiB sem executar scripts ou carregar imagens. Mantém até 40 endereços durante a sessão. Use Visual para páginas dinâmicas. A busca integrada usa o leitor HTTP e extrai links e trechos de páginas de resultados. Quando o buscador não fornece resultados legíveis, a Pipa pede autorização antes de repetir a consulta no Bing. Para sites com scripts, use Visual (WebView2). São ambientes destinados à leitura pública, sem suporte a downloads, logins ou transações. Sites com restrições de acesso ou conteúdo gerado por scripts podem apresentar leitura incompleta. Não há isolamento de rede garantido.

Os testes opcionais --studio-test goal usam um provedor local simulado, uma janela temporária, capturas dessa janela e entrada real do Windows. --reader-test memory abre o modo Texto e mede o modo visual em example.org. --reader-test search também visita o Bing e fontes públicas. Os resultados de memória variam com a página e o cache.

## Configurações e conexões

O seletor do chat controla o perfil de aprovação. Em Provedores, expanda uma linha, configure a conexão e salve para torná-la ativa. Se expandir outro provedor, os campos serão recarregados. Os dados salvos continuam disponíveis. Use a linha personalizada para APIs compatíveis. Para modelos com ferramentas nativas, confira o suporte do provedor.

Servidor usa os endereços dos agentes adicionados manualmente. As consultas usam [OpenCode /api/info e /api/plugin](https://opencode.ai/docs/build/api) e, para versões anteriores, [/global/health](https://github.com/anomalyco/opencode/blob/dev/services/site/src/docs/v1/content/server.mdx). A consulta não usa a chave de IA, não faz login e não envia chats ao servidor. Use o navegador para abrir a interface de servidores que exigem login. Os servidores MCP são gerenciados separadamente em Extensões. Importar SKILL.md lê apenas texto. Scripts e recursos externos não são executados.

Os ícones são derivados de Phosphor Icons 2.1.1, com licença em %LOCALAPPDATA%/Programs/Pipa/Phosphor-LICENSE.txt.

## Usar extensões no chat

Em Configurações → Extensões, instale uma opção e depois use o botão + no chat. Para plugins e MCP, selecione um perfil de aprovação. O planejamento em etapas pode escolher extensões habilitadas quando o envio de resultados ao modelo estiver autorizado. O provedor de IA recebe as instruções das habilidades que você usar. Não inclua segredos.

- **MCP** — Adicione Microsoft Learn ou um servidor confiável com Streamable HTTP. Descubra as ferramentas e instale só as necessárias. Expanda a ferramenta instalada, escolha a categoria em Computador e selecione Perguntar ou Permitir. Vale a regra mais restritiva. Para experimentar, escolha microsoft_docs_search, use a categoria de pesquisa e envie `{"query":"WPF TextBlock LineHeight"}`. A Pipa controla a chamada. As ações realizadas no servidor dependem dele. São aceitas respostas JSON e SSE, com HTTPS ou HTTP local. Não há autenticação OAuth nem transporte stdio.
- **Plugins** — Experimente Contador de palavras ou importe [Maiúsculas](Exemplos/maiusculas.pipa.json). O pacote JSON contém nome, versão, descrição e código JavaScript. A função run recebe e devolve texto. O interpretador Jint roda em outro processo, com limites de execução e sem APIs de arquivos ou rede expostas. Use apenas código de confiança. Pacotes npm do OpenCode não são compatíveis.
- **Habilidades** — Instale Revisão de texto ou importe um SKILL.md. Selecione a habilidade no chat e escreva o pedido. As instruções são texto, sem execução de scripts nem concessão de permissões.

Para repetir o teste local, compile Tests.cs como PipaTeste.exe usando a função Build-Pipa em build.ps1 e execute test_mcp.py em um ambiente Python com mcp==1.30.0 antes da remoção do executável de teste. A opção --mcp-learn do executável de teste consulta documentação pública e precisa de internet.
