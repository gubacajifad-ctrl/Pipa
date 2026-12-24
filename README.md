# Pipa para Windows

Uma raposa em pixel art para conversar por voz ou texto, pesquisar na web e organizar lembretes. A transcrição local em português acompanha o aplicativo.

**[Baixar instalador para Windows x64](https://github.com/gubacajifad-ctrl/Pipa/releases/latest/download/Pipa-Setup-x64.exe)** · [ZIP portátil](https://github.com/gubacajifad-ctrl/Pipa/releases/latest/download/Pipa-Windows-x64.zip) · [Versões e integridade](https://github.com/gubacajifad-ctrl/Pipa/releases)

## Primeira instalação

1. No Windows 10 ou 11 de 64 bits com .NET Framework 4.8, abra **Pipa-Setup-x64.exe** e escolha **Instalar**. Feche a Pipa antes de atualizar.
2. Acompanhe o progresso. O instalador cria atalhos na Área de Trabalho e no menu Iniciar. Ao concluir, clique em **Abrir Pipa**.
3. Clique duas vezes na raposa e abra **Configurações → Provedores**. Conecte seu próprio provedor ou modelo local e revise as permissões antes de autorizar ações.

Para usar a edição portátil, extraia o ZIP inteiro em uma pasta gravável e abra Pipa.exe. O navegador visual usa o Microsoft Edge WebView2 Runtime. A leitura de páginas em texto funciona separadamente.

| Gesto | Ação |
| --- | --- |
| Clique esquerdo | Iniciar a gravação. Clique novamente para transcrever e enviar. |
| Botão direito | Abrir ou recolher o chat pequeno |
| Dois cliques | Abrir a tela cheia |
| Arrastar | Mover a raposa e salvar a posição |
| Esc | Voltar ao modo anterior |

## Arquivos e privacidade

O instalador usa `%LOCALAPPDATA%\Programs\Pipa`. O programa fica na raiz, o transcritor em `voz` e suas configurações, conversas e lembretes em `Dados`. A atualização e a desinstalação preservam essa pasta. Para remover o programa, use **Configurações do Windows → Aplicativos → Pipa**.

O reconhecimento local não exige enviar o áudio a um serviço externo. O texto transcrito pode seguir para o modelo escolhido. As ferramentas respeitam as permissões configuradas. Evite compartilhar a pasta de dados.

O instalador ainda não tem assinatura digital. Confira o arquivo SHA256SUMS.txt da versão antes de instalar. Se o Windows bloquear a execução, mantenha as proteções ativas.

## Documentação

- [Guia do aplicativo](docs/GUIA.md)
- [Arquitetura e módulos](docs/ARCHITECTURE.md)
- [Compilação, testes e publicação](docs/DISTRIBUICAO.md)
- [Exemplo de extensão local](examples/maiusculas.pipa.json)
