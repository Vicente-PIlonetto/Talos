# Compatibilidade

Alvo: Windows 10 22H2 e Windows 11, x64, .NET 10 self-contained. A publicação WPF em arquivo único ainda inclui DLLs nativas do WPF; a pasta portátil completa deve ser distribuída. O instalador NSIS contém esses arquivos.

Compilação cruzada no Linux: realizada. Execução gráfica, Windows Print Spooler, WMI/CIM, dispositivos PnP, PowerShell 5.1, PnPUtil e compatibilidade de driver: ainda não validados em uma instalação Windows real. A consulta PnP usa `Get-PnpDevice`; chamadas diretas a SetupAPI e Configuration Manager ainda não foram implementadas. Wine não substitui essa validação. Impressão física não foi testada.
