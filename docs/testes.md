# Relatório de testes

Ambiente de desenvolvimento: Arch Linux x64, .NET SDK 10.0.114. Os testes de `Talos.Core` rodam em Linux. A compilação WPF usa `EnableWindowsTargeting`. O executável e o instalador foram gerados para win-x64, sem execução gráfica em Windows neste ambiente.

Cobertura automatizada inclui parsing de VID/PID, porta USB ausente, associação incorreta, filho USBPRINT ausente, dispositivo desconectado, Spooler parado, driver ausente, proteção de porta de outro dispositivo, recuperação POS-80C, falha de comando, timeout, cancelamento, validação final, relatório, configurações, tema e teste de rede com ping sem resposta.

Pendente em ambiente Windows: inicialização e navegação WPF, temas e DPI, execução dos scripts `.bat`/`.ps1`, APIs de impressão, eventos, PnPUtil, instalador, impressão física e hardware POS-80C/Epson/Argox. O pipeline inclui um teste de inicialização que exige a criação da janela principal. O pipeline Windows só poderá ser validado após o código estar no repositório remoto.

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

Os 38 testes são unitários e de fluxo com fixtures/mocks multiplataforma. Não há teste de integração executado em Windows nem teste físico de impressora. Os scripts de build Windows e o teste de inicialização do pipeline não foram executados localmente, pois o ambiente é Linux. Houve apenas a tentativa exploratória de inicialização por Wine descrita acima.
