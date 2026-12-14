# Recuperação USB

O fluxo recebe nome de fila, InstanceId do dispositivo USB presente, porta esperada e autorização opcional para cancelar trabalhos dessa fila. O Talos valida que o serviço do dispositivo é `usbprint`. Se a porta já pertencer a outro InstanceId, interrompe sem alteração.

Em seguida, reinicia apenas o dispositivo selecionado com PnPUtil e solicita nova enumeração da sua subárvore. Reinicia o Spooler somente se a porta ainda não tiver identidade confirmada. Aguarda até o prazo configurado por uma porta enumerada cujo dispositivo USBPRINT filho aponte para o mesmo dispositivo pai. Só então executa `Set-Printer -PortName`. A validação final verifica em conjunto fila, porta, dispositivo presente e Spooler em execução. O relatório de etapas registra qualquer falha e não declara impressão física.

No cenário POS-80C usado nos testes, a fila começa em USB002, que pertence à Epson; USB001 pertence ao dispositivo POS e está inicialmente indisponível; USB003 pertence à Argox. O teste confirma que só a POS muda para USB001 e que apenas o InstanceId da POS é reiniciado. VID/PID, InstanceId e USB001 são dados da fixture, não constantes do algoritmo.

Se não houver vínculo USBPRINT pai/porta após a reenumeração, o Talos não aplica a associação. O técnico deve confirmar a identidade e investigar a enumeração do dispositivo no Windows.
