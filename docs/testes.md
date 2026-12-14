# Relatório de testes

Ambiente local: Arch Linux x64, .NET SDK 10.0.114. A compilação WPF usa `EnableWindowsTargeting`. A validação Windows foi executada no runner `windows-latest` do GitHub Actions.

Cobertura automatizada inclui parsing de VID/PID, porta USB ausente, associação incorreta, filho USBPRINT ausente, dispositivo desconectado, Spooler parado, driver ausente, proteção de porta de outro dispositivo, recuperação POS-80C, falha de comando, timeout, cancelamento, validação final, relatório, configurações, tema e teste de rede com ping sem resposta.

Pendente: inspeção visual de contraste e legibilidade, alterações do tema do Windows durante a execução, DPI 100/125/150%, resoluções 1366×768 e 1920×1080, menus de contexto e diálogos, execução de reparos administrativos, instalação e desinstalação efetiva do instalador, impressão física e hardware POS-80C/Epson/Argox. A automação de interface testa abertura e seleção, sem verificar visualmente o resultado de cada tema.

O aviso NU1900 durante restore/build indica que a consulta de vulnerabilidades do NuGet não pôde acessar o índice remoto; não representa aprovação de segurança dos pacotes.

## Execução local de 2026-12-14

| Verificação | Resultado |
|---|---|
| `dotnet --info` | SDK 10.0.114 em Arch Linux x64 |
| `dotnet restore Talos.sln` | Concluído; aviso NU1900 |
| `dotnet build Talos.sln -c Debug --no-restore -m:1` | Concluído; 0 erros, 1 aviso NU1900 |
| `dotnet test Talos.sln -c Debug --no-build -m:1` | 38 aprovados, 0 reprovados, 0 ignorados |
| `dotnet build Talos.sln -c Release --no-restore -m:1` | Concluído; 0 erros, 1 aviso NU1900 |
| `dotnet test Talos.sln -c Release --no-build -m:1` | 38 aprovados, 0 reprovados, 0 ignorados |
| `dotnet publish ... -c Release -r win-x64 --self-contained true --no-restore -m:1` | Concluído; Talos.exe e cinco DLLs nativas |
| `makensis installer/Talos.nsi` | Concluído; TalosSetup.exe |
| `7z t` nos dois pacotes | Integridade de arquivo aprovada |

Os testes TRX estão em `reports/debug` e `reports/release`. O ZIP portátil está em `dist/TalosPortable.zip`; o instalador está em `dist/TalosSetup.exe`.

Durante a implementação, a compilação WPF identificou um evento de mouse referenciado na classe incorreta; foi corrigido e recompilado. A primeira compilação NSIS identificou `SetRegView` fora de seção; foi movido para as seções apropriadas. Não restaram erros de compilação conhecidos.

Uma tentativa exploratória de inicialização com Wine revelou uma exceção de binding na tela de histórico: a propriedade somente leitura `HistoryDetail` recebia binding bidirecional. O binding foi ajustado para leitura unidirecional, assim como `NetworkResultText`. Após nova compilação e publicação, o processo permaneceu ativo por 20 segundos no Wine, sem repetir a exceção. Isso não constitui validação de interface em Windows.

Os 38 testes de núcleo usam fixtures e mocks multiplataforma. Os três testes de integração consultam o inventário e a API nativa do Spooler no runner Windows e verificam a recusa de reiniciar um dispositivo não USB. Eles não executam reparo e não substituem uma validação com impressora física. `build.bat`, `build.ps1`, `test.bat`, `publish.bat` e `package.bat` passaram no pipeline Windows. A automação WPF foi executada no runner Windows, não no ambiente Linux local.

## Execução Windows e Linux no GitHub Actions

Execução com todos os scripts: [Build and test #49334799426](https://github.com/Vicente-PIlonetto/Talos/actions/runs/49334799426), concluída com sucesso em 2026-12-14.

| Verificação | Resultado |
|---|---|
| Linux, `Talos.Core.Tests` Release | 38 aprovados, 0 reprovados, 0 ignorados |
| Windows, solution Debug | 38 testes de núcleo + 3 de integração aprovados; 0 reprovados, 0 ignorados |
| Windows, solution Release | 38 testes de núcleo + 3 de integração aprovados; 0 reprovados, 0 ignorados |
| Windows, integração Release explícita | 3 aprovados, 0 reprovados, 0 ignorados |
| Windows, builds Debug e Release | Concluídos |
| Windows, publicação `win-x64` self-contained | Concluída |
| Windows, automação de interface | Janela criada; 14 telas abertas; modos Automático, Claro e Escuro selecionados |
| Windows, scripts `build.bat`, `build.ps1`, `test.bat` | Concluídos, com códigos de saída zero |
| Windows, `package.bat` e NSIS | Concluídos; ZIP portátil e `TalosSetup.exe` publicados como artefatos |
| Integridade dos artefatos baixados | `7z t` aprovado para ZIP portátil e instalador |

Os TRX e os pacotes da execução anterior aprovada estão em `dist/ci-final`; os da execução com todos os scripts ficam em `dist/ci-49334799426`. Uma execução anterior do teste de interface falhou porque o Windows PowerShell 5.1 interpretou incorretamente os acentos de um script sem marca de codificação UTF-8. O script foi corrigido e as execuções seguintes passaram. Essa falha não foi ignorada nem desabilitada.
