# Menu de contexto no topo do Windows 11

Status: **pendente** (é o próximo marco, v0.3).

## Situação atual

A integração da v0.2 usa verbos clássicos de registro (`HKCU\Software\Classes\*\shell\...`),
que no Windows 11 aparecem em **"Mostrar mais opções"**. Funciona, mas não é o menu principal.

## O que falta

O menu principal do Win11 só aceita extensões "modernas", que exigem:

1. **Pacote MSIX esparso (sparse)** com `Package.appxmanifest`
   - extensão `windows.comServerExtension` (servidor COM in-proc)
   - extensão `windows.fileExplorerContextMenus` declarando os verbos para `*` e `Directory`
2. **Servidor COM in-proc** implementando `IExplorerCommand`
   (DLL nativa x64, exportando `DllGetClassObject` / `DllCanUnloadNow`)
3. **Registro do pacote** para o usuário:
   `Add-AppxPackage -Register AppxManifest.xml -ExternalLocation <pasta do exe>`
   (em desenvolvimento, dispensa assinatura; distribuição pública exige assinatura)
4. Rebuild do VeloCopy com identidade do pacote (nome/Publisher) consistente

## Ambiente

Esta máquina tem Visual Studio Build Tools (MSVC) e Windows SDK, então dá para
compilar a DLL COM. Precisa validar `makeappx`/assinatura e testar o registro do
pacote esparso de ponta a ponta (e visualmente, o menu).

## Alternativas mais simples

- Continuar no menu clássico + "Enviar para" (estado atual)
- Explorar o `IExplorerCommand` via `IObjectWithSelection` para múltiplos itens
