# Contribuindo com o VeloCopy

Valeu pelo interesse! O projeto é pequeno e está aberto a ideias, testes e código.

## Ambiente

- Windows 10/11 x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- (opcional) PowerShell para os testes

## Rodando localmente

```powershell
cd src
dotnet build -c Release
# exe em src\bin\Release\net10.0-windows\VeloCopy.exe
```

## Testes

```powershell
powershell -ExecutionPolicy Bypass -File tests\smoke.ps1
```

O smoke test cobre: cópia com verificação, pular existentes, parada suave, pular arquivo,
mover no mesmo volume e mover entre volumes (este último é pulado se não houver outro disco).

## Gerando os pacotes

```powershell
powershell -ExecutionPolicy Bypass -File build-release.ps1
```

Saída em `dist\`: `VeloCopy-<versao>-portable.zip` e `VeloCopy-<versao>-installer.zip`.

## Estrutura

```
src\
  CopyEngine.cs   motor de copia/movimento (I/O direto, pipeline, workers)
  NativeIo.cs     P/Invoke do kernel32
  MainForm.cs     interface WinForms
  Theme.cs        cores e controles customizados
  CliRunner.cs    modo --cli (headless)
  ShellIntegration.cs  menu de contexto via registro
tests\smoke.ps1   teste de fumaca do motor
tools\            geracao de icone
docs\             notas de design
installer\        scripts do instalador
```

## Como ajudar

- **Reportou bug?** Abra uma issue com: o que fez, o que esperava, o que aconteceu (se possível, o log ou um print).
- **Ideia de recurso?** Abra uma issue descrevendo o caso de uso.
- **Código?** Faça um fork, crie uma branch (`feat/minha-ideia` ou `fix/meu-bug`), mantenha o estilo do código existente e abra um Pull Request explicando a mudança.

## Escopo atual

O foco é ser um utilitário de copiar/mover rápido e unificado:
motor de I/O eficiente, integração com o Explorer e uma GUI enxuta.
Sincronização, backup, rede e criptografia estão fora do escopo por enquanto.
