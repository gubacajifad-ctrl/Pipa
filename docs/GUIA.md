# Guia de uso

## Persona e chat compacto

Na tela cheia, em Configurações → Persona, escreva o estilo e o papel da Pipa e salve. O campo acompanha o chat com o modelo. Consultas locais e dados diretos têm formato próprio. O painel compacto mantém o chat e a troca de modelo. Clique duas vezes na raposa para acessar configurações e agenda.

## Mensagens e pesquisa

No modo Agir, com a permissão de pesquisa, perguntas como “qual a temperatura em SJP MA”, “vai chover amanhã em São Paulo SP?” e “qual a cotação do dólar hoje?” usam o leitor HTTP interno. A sigla SJP MA corresponde a São João dos Patos, Maranhão. A previsão usa Open-Meteo e as cotações de dólar, euro e bitcoin em reais usam AwesomeAPI. As respostas mostram data e fonte. Perguntas de notícias e buscas explícitas trazem resultados com links. Não há navegador visual em segundo plano para essas consultas.

Passe o mouse sobre a mensagem ou use Tab para revelar o botão de copiar no canto inferior direito. Ele copia o texto da mensagem sem o nome da Pipa.

Use + → Pesquisar na web ou escreva “Pesquise sobre energia solar”. Para pedir uma síntese, diga “Pesquise e resuma energia solar”. As pesquisas continuam sujeitas às permissões configuradas. Os links HTTPS públicos das respostas abrem o navegador da Pipa. No modo Texto, os resultados exibem domínio, título e trecho. Google, Bing e DuckDuckGo podem mudar o formato das páginas ou bloquear consultas automatizadas.

## Dados e privacidade

A proteção DPAPI é vinculada à conta do Windows. Não protege contra programas executados pela mesma conta. A posição da janela fica em texto simples. O áudio é temporário e pode ficar no disco se o processo for encerrado abruptamente. Um servidor de voz personalizado recebe a gravação. O provedor de conversa recebe as mensagens necessárias à resposta, inclusive o contexto recente da sessão. Use apenas servidores confiáveis.

Nova conversa reinicia o contexto enviado à IA. Histórico permite buscar por título e retomar conversas. Cada novo chat salvo fica em um arquivo separado em Dados/PipaFox.chats, com mensagens protegidas pela conta do Windows. A primeira mensagem serve de título. Recentes mostra até cinco chats, com prioridade para os fixados. Passe o mouse ou use Tab para acessar Renomear, Fixar, Mover para projeto e Excluir. As informações de organização são protegidas pela conta do Windows. A exclusão exige confirmação. Mover um chat o associa a um projeto sem alterar a pasta autorizada para o agente. Ao reabrir uma conversa, até 20 mensagens podem voltar ao contexto do chat comum. O arquivo único das versões antigas aparece como Conversas anteriores e não é enviado automaticamente ao modelo. A lista de modelos pode conter modelos sem suporte ao chat. Ações propostas pela IA exigem confirmação.

## Agenda e aprovações

Em Minhas tarefas, selecione o dia no calendário e clique em Nova tarefa. Dê um título, escreva a categoria e defina o horário local se desejar. A repetição diária começa na data escolhida. Marcar uma ocorrência mantém as demais pendentes. Editar a rotina altera a série inteira. Tarefas antigas sem data continuam visíveis. A criação manual funciona antes da configuração da IA.

Preferências da agenda permite escolher o horário padrão, ocultar tarefas concluídas e habilitar lembretes. Com uma sessão iniciada, o Windows pode exibir o título da tarefa na Central de Notificações mesmo com a Pipa fechada. Permita notificações da Pipa nas configurações do Windows. O modo Não incomodar pode ocultar o aviso. Clicar no corpo abre a agenda. Adiar posterga o aviso em dez minutos. Concluir afeta a ocorrência indicada. Os botões expiram após 48 horas. Uma edição da tarefa invalida o aviso anterior. Os horários usam a hora local e têm precisão de um minuto. O computador desligado ou suspenso não recebe avisos em tempo real.

A agenda é parte do executável instalado em %LOCALAPPDATA%\Programs\Pipa. O módulo nativo de lembretes registra o protocolo de notificação e programa um único disparo na sessão da conta do Windows. Cada alteração recalcula o próximo horário. Quando chega a hora, Pipa.exe --agenda-deliver envia os avisos pelo WinRT e programa apenas o próximo horário pendente. Sem tarefas futuras, remove o agendamento. Não fica nenhum monitor ativo com a Pipa fechada.

Para restaurar a integração, feche a Pipa e execute Pipa.exe --agenda-init na pasta de instalação. O atalho na Área de Trabalho abre essa versão. A pasta Dados da instalação guarda a agenda, as configurações e os chats ativos. O computador precisa estar ligado e com a sessão iniciada para avisos pontuais.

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

Use a versão x64 com o Runtime do Edge WebView2 instalado. Mantenha HtmlAgilityPack.dll (1.13.2) e as três DLLs do WebView2 junto do executável. As configurações ficam na barra lateral da tela cheia.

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

Cada pedido tem um orçamento de quatro minutos. Use a opção Parar. O cancelamento é cooperativo, não desfaz ações, e diálogos ou chamadas do Windows em curso podem precisar terminar. Em caso de erro, confirme o estado real da janela antes de repetir. O modelo pode errar ao interpretar pedidos, páginas e imagens.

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

Para repetir o teste local, compile Tests.cs como PipaTeste.exe usando a função Build-Pipa em build.ps1 e execute tests/test_mcp.py em um ambiente Python com mcp==1.30.0 antes da remoção do executável de teste. A opção --mcp-learn do executável de teste consulta documentação pública e precisa de internet.

## Alterar módulos com a Pipa

Em **Configurações → Extensões → Plugins**, expanda **Pipa · Texto do balão** ou um plugin local e selecione **Modificar com a Pipa**. Use o modo Agir. Confira a permissão do módulo e de envio à IA.

1. Descreva a mudança. Por exemplo, “Mostre só os 50 primeiros caracteres e acrescente reticências se o texto for maior”.
2. Informe uma entrada fictícia e, se quiser comparar exatamente, o resultado esperado. **Gerar proposta** pede confirmação para enviar o pedido e o código atual ao provedor. Não inclua segredos no código ou no pedido.
3. Revise o código e clique em **Testar proposta**. O teste executa JavaScript em processo local com limites de tempo e memória. Revise o resultado. Um exemplo bem-sucedido não garante todos os casos.
4. **Aplicar código testado** salva a revisão. Plugins voltam à permissão Perguntar. No módulo da Fox, selecione **Ativar no balão** para usar o novo formato. O histórico mantém o texto original.
5. **Restaurar versão anterior** recupera a última revisão. Só uma versão anterior é mantida.

O módulo da Fox processa respostas de até 8.000 caracteres. Em caso de erro ou demora, o balão usa o texto original. O editor não altera o executável, as permissões do computador nem servidores MCP.
