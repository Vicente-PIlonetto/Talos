# Arquitetura técnica

O fluxo principal é `Talos.App → Talos.Core → IPrintEnvironment ← Talos.Windows`. A interface depende dos serviços por construtor. O diagnóstico e a recuperação operam sobre `Snapshot` e não acessam diretamente WPF, registro ou processos. Testes substituem `IPrintEnvironment` por fixtures.

`Talos.Windows` consulta filas e portas com `EnumPrintersW` e `EnumPortsW`. Usa PowerShell 5.1 com comandos codificados e parâmetros serializados em Base64/JSON para consultar Get-Printer, Get-PnpDevice, WMI/CIM, eventos e registro do USB Monitor. As ações externas usam `ProcessStartInfo.ArgumentList`, saída e erro capturados, código de retorno, cancelamento e prazo. PnPUtil reinicia somente o InstanceId selecionado. Não há alteração direta no registro durante o reparo.

O estado do tema usa ResourceDictionaries. No modo automático, consulta `AppsUseLightTheme` e reage a alterações de preferência do Windows e à verificação periódica. Configurações são JSON por usuário; histórico local é JSON. O processo não instala serviços nem executa tarefas em segundo plano após encerrar.

Limite operacional: APIs nativas do Spooler podem bloquear quando o serviço está defeituoso. A consulta ocorre fora da thread de interface, mas o Windows não oferece cancelamento intrínseco para todas as chamadas nativas.
