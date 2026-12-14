# Talos

Aplicativo Windows para consulta, diagnóstico e reparo seletivo do ambiente de impressão. Projeto standalone em C#/.NET 10 e WPF.

## Estado funcional

- Inventário de impressoras, portas, drivers e dispositivos USB.
- Diagnóstico de Spooler, filas, drivers ausentes, portas USB não enumeradas, associações com identidade física conhecida, dispositivos USBPRINT e eventos recentes.
- Recuperação guiada de impressora USB com reinicialização seletiva do dispositivo, reenumeração, reinício do Spooler, espera pela porta, reassociação e validação final.
- Consulta e cancelamento individual de trabalhos, página de teste do Windows, impressora padrão, remoção de fila e diálogos nativos de adição, propriedades e preferências.
- Criação de porta TCP/IP, associação manual de fila a porta e remoção de porta não utilizada.
- Consulta de eventos do PrintService, PnP e Spooler e trechos relevantes do `setupapi.dev.log`.
- Testes DNS, TCP e ping para host e porta informados, sem varredura de rede.
- Relatórios JSON, TXT e CSV, com opção de anonimização, e histórico local.
- Temas claro, escuro e automático, com atualização durante a execução.

As operações administrativas dependem dos privilégios do processo. O Talos consulta o ambiente sem exigir elevação; reparos que precisem de administração retornam o erro do Windows quando o acesso é negado. A impressão física precisa ser confirmada pelo técnico.

## Requisitos

Windows 10 22H2 ou Windows 11 x64. A distribuição portátil inclui o runtime .NET 10 e as bibliotecas nativas do WPF. Não requer conta ou conexão externa para funções locais.

## Instalação e uso

Na versão portátil, mantenha todos os arquivos da pasta `publish` juntos e execute `Talos.exe`. O instalador `TalosSetup.exe` oferece diretório de instalação, atalho no menu Iniciar e atalho opcional na área de trabalho.

Selecione uma impressora em **Impressoras** para carregar a fila, abrir preferências ou solicitar a página de teste. **Diagnóstico** consulta o estado atual. Em **Reparo USB**, selecione a fila e o dispositivo físico e informe a porta esperada. O Talos exige que a identidade da porta seja confirmada após a reenumeração antes de alterar a associação. A opção de cancelar trabalhos afeta somente a fila selecionada e pede confirmação.

As configurações ficam em `%LOCALAPPDATA%\Talos\settings.json`. Para armazená-las junto ao executável portátil, crie `portable.flag` na pasta do aplicativo, desde que ela seja gravável. O histórico fica em `%LOCALAPPDATA%\Talos\history`; relatórios exportados ficam em `Documentos\Talos\Relatorios`.

## Compilação e testes

```text
dotnet restore Talos.sln
dotnet build Talos.sln -c Debug --no-restore -m:1
dotnet test Talos.sln -c Debug --no-build -m:1
dotnet build Talos.sln -c Release --no-restore -m:1
dotnet test Talos.sln -c Release --no-build -m:1
dotnet publish src/Talos.App/Talos.App.csproj -c Release -r win-x64 --self-contained true -m:1
```

No Windows, `build.bat`, `build.ps1`, `test.bat`, `publish.bat` e `package.bat` executam essas operações. O instalador usa NSIS 3. O pipeline em `.github/workflows/build.yml` compila no Windows e testa a biblioteca central também no Linux.

## Arquitetura

`Talos.Core` contém modelos, diagnóstico, recuperação, relatórios, rede e configurações sem dependência de WPF. `Talos.Windows` consulta o Spooler via API nativa e usa PowerShell 5.1/PnPUtil para inventário e ações específicas. `Talos.App` contém a interface WPF e a composição das dependências. Os testes multiplataforma ficam em `tests/Talos.Core.Tests`; as consultas de integração Windows ficam em `tests/Talos.Integration.Tests`.

## Limitações conhecidas

Esta versão ainda não oferece instalação de drivers por INF, criação de porta local ou configuração detalhada de portas existentes, suporte direto a ESC/POS, configuração dedicada de compartilhamentos, reparo avançado por etapas individuais, elevação sob demanda nem gerenciamento completo de dispositivos USB. A identificação física de uma porta USB depende do dispositivo filho USBPRINT com vínculo ao dispositivo pai; quando essa evidência não existe, o reparo automático interrompe a reassociação. A associação manual em **Portas** exige escolha e confirmação do técnico. O diagnóstico não usa ausência de eventos como prova de normalidade.

Veja `docs/compatibilidade.md` e `docs/testes.md` para o estado da validação.
