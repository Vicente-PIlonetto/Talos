# Compatibilidade

Alvo: Windows 10 22H2 e Windows 11, x64, .NET 10 self-contained. A publicação WPF em arquivo único ainda inclui DLLs nativas do WPF; a pasta portátil completa deve ser distribuída. O instalador NSIS contém esses arquivos.

Compilação cruzada no Linux: realizada. No runner Windows, a aplicação criou a janela principal, abriu as 14 telas e alternou os modos Automático, Claro e Escuro. Testes de integração consultaram o Spooler pela API nativa e o inventário por PowerShell 5.1, WMI/CIM e PnP. Isso valida as consultas no ambiente do runner, que não representa uma estação comercial com impressoras físicas.

Reinicialização via PnPUtil, instalação e remoção de drivers, comunicação com impressora, impressão física, reparo USB e compatibilidade específica com POS-80C/Epson/Argox não foram validados em hardware. A consulta PnP usa `Get-PnpDevice`; chamadas diretas a SetupAPI e Configuration Manager ainda não foram implementadas. DPI, resoluções específicas e acessibilidade exigem validação visual adicional. Wine foi utilizado apenas como teste exploratório e não substitui Windows.
