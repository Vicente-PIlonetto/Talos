# Serviços de impressão

O inventário de filas e portas usa o Spooler nativo como fonte principal. PowerShell fornece dados complementares de drivers, dispositivos PnP, serviços e registro. Uma porta do registro que não aparece na enumeração do Spooler é apresentada como não enumerada; isso não comprova que o dispositivo físico está defeituoso.

O cancelamento individual usa `Remove-PrintJob` com impressora e ID. O cancelamento durante reparo usa `Get-PrintJob -PrinterName` e remove apenas os documentos dessa fila, após confirmação. Reiniciar o Spooler pode interromper outras filas e sempre pede confirmação na interface. A página de teste usa `Win32_Printer.PrintTestPage` e informa apenas que o pedido foi aceito pela API; o técnico confirma a saída física.

As operações de fila e serviço retornam erro em acesso negado. O aplicativo não modifica políticas Point and Print, firewall, SMB ou assinatura de drivers.
