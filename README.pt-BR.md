# VeloCopy

[![Release](https://img.shields.io/github/v/release/Fand-labs/VeloCopy?color=e5484d)](https://github.com/Fand-labs/VeloCopy/releases)
[![Licença](https://img.shields.io/badge/licen%C3%A7a-MIT-e5484d)](LICENSE)
[![Plataforma](https://img.shields.io/badge/plataforma-Windows%2010%2F11%20x64-23252a)](#requisitos)
[![.NET](https://img.shields.io/badge/.NET-10-23252a)](https://dotnet.microsoft.com)

[English](README.md) · **Português (Brasil)**

<p align="center">
  <img src="assets/social-preview.png" alt="VeloCopy — cópia e transferência de arquivos rápida para Windows" width="800">
</p>

Utilitário de **copiar e mover** arquivos para Windows: rápido, direto e minimalista.

Página do projeto: **https://fand-labs.github.io/pt-BR/#velocopy**

## Recursos

- **Copiar e mover** como ações de primeira classe; mover no mesmo disco é um rename instantâneo.
- **I/O direto** (`FILE_FLAG_NO_BUFFERING`) com buffers alinhados ao setor, pipeline
  leitor → escritor em threads separadas e pool de workers para muitos arquivos — as mesmas
  ideias do FastCopy.
- **Transferências SSD → HDD**: verifica se origem e destino estão no mesmo disco e escolhe a
  estratégia de fluxo para cada caso.
- **Menu de contexto do Explorer** (estilo 7-Zip) e atalhos em "Enviar para".
- **GUI enxuta** que mostra o que está acontecendo em tempo real (arquivos concluídos, arquivo
  atual com %, velocidade).
- **Fila de transferências**: enfileire cópias e movimentos enquanto outra transferência roda.
- **Sem pré-análise**: começa a copiar imediatamente, o progresso cresce conforme descobre os
  arquivos.
- **Tempo restante inferido aos poucos** (sem varrer tudo antes) e lista ao vivo.
- **Cancelar com opções**: terminar o arquivo atual e parar, parar agora, ou apagar o parcial.
- **Retomada**: rodar de novo com "Sobrescrever" desmarcado pula o que já foi copiado.
- **Verificação opcional por xxHash64** depois da cópia (tamanho + hash de origem e destino).

## Requisitos

- Windows 10/11 x64.
- Nenhuma instalação do .NET é necessária para os pacotes de release (exe único auto-contido).

## Baixar e usar

Pacotes na página de [Releases](https://github.com/Fand-labs/VeloCopy/releases):

- **Portátil**: extraia `VeloCopy-0.2.0-portable.zip` e rode `VeloCopy.exe` de qualquer pasta
  (pendrive também funciona). Para o menu de contexto: **⋯ → Instalar menu de contexto do Explorer**.
- **Instalador**: extraia `VeloCopy-0.2.0-installer.zip` e rode `Instalar.cmd` (instala em
  `%LOCALAPPDATA%\Programs\VeloCopy`, sem admin; cria atalho no Menu Iniciar, menu de contexto
  e entrada de desinstalação).

No Windows 11 os itens do menu de contexto aparecem em **"Mostrar mais opções"** (menu clássico).

Links diretos da versão atual (0.2.0):

| Arquivo | Download | SHA-256 |
|---|---|---|
| VeloCopy-0.2.0-portable.zip | [baixar](https://github.com/Fand-labs/VeloCopy/releases/download/v0.2.0/VeloCopy-0.2.0-portable.zip) | `e6ec7cff1d4ccc7d956c9866405d4a346263b7048f3877245f6a518f0cbcb89f` |
| VeloCopy-0.2.0-installer.zip | [baixar](https://github.com/Fand-labs/VeloCopy/releases/download/v0.2.0/VeloCopy-0.2.0-installer.zip) | `c05bef0483258c5b5d72c201d7134b316c0f62c6dee8b9197b380f8b930316a9` |

Confira antes de executar:

```powershell
Get-FileHash .\VeloCopy-0.2.0-portable.zip -Algorithm SHA256
```

Os executáveis **ainda não têm assinatura de código** (verificado com `Get-AuthenticodeSignature`,
status `NotSigned`), então o SmartScreen pode mostrar um aviso.

## Usar

**GUI**: arraste arquivos/pastas (ou use os botões), escolha o destino e clique **Copiar** ou
**Mover**.
**Fila**: botão **Fila** → adicionar à fila (copiar/mover) enquanto outra transferência roda.
Minimizar manda para a bandeja do sistema.

**Linha de comando** (sem janela):

```
VeloCopy.exe --cli [--move] [--verify] [--no-overwrite] --to=DESTINO origem1 [origem2...]
```

Execução real do pacote portátil 0.2.0 (`--cli --verify`, arquivo de teste de 4,8 MB, caminhos
encurtados):

```
  +  C:\demo\src\notes.txt  15 B  0,0 MB/s  xxh64:c1b39fe32e4ddd20
  +  C:\demo\src\sample.bin  4,8 MB  57,0 MB/s  xxh64:38886c252c498dc0
RESULTADO: 2 arquivos, 1 pastas, 4,8 MB, 0 renomeados, 0 pulados, 0 erros, 0,1s (50,1 MB/s)
```

A velocidade depende dos discos, do tamanho dos arquivos e da quantidade de dados por arquivo;
esta execução curta só mostra que o motor e a verificação funcionam.

## Limitações da v0.2

- Sem ACL / streams alternativos / pontos de reparse (junctions são pulados).
- Colisão de nomes: só sobrescrever ou pular (sem renomear).
- Integração de menu no Win11 apenas no menu clássico (o menu principal exige pacote MSIX + COM,
  ver `win11-context-menu.md`).
- Pasta de origem com mesmo nome no destino é mesclada.

## Roadmap

- [ ] v0.3: menu no topo do Windows 11 (MSIX + COM)
- [ ] Retomada de cópia interrompida
- [ ] Mais opções de colisão (renomear, perguntar)
- [x] Publicação no GitHub e releases

## Desenvolver

```
cd src
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File ..\tests\smoke.ps1   # testes do motor
powershell -ExecutionPolicy Bypass -File ..\build-release.ps1 # gera os pacotes em dist\
```

Stack: C# / .NET 10 + WinForms (UI) com motor de I/O em Win32 via P/Invoke (`CreateFile`,
`ReadFile`/`WriteFile`, buffers alinhados, pipeline leitor → escritor, pool de workers).

## Estrutura

```
src\
  CopyEngine.cs        motor de copia/movimento (I/O direto, pipeline, workers)
  NativeIo.cs          P/Invoke do kernel32
  MainForm.cs          interface WinForms
  Theme.cs             cores e controles customizados
  CliRunner.cs         modo --cli (headless)
  ShellIntegration.cs  menu de contexto via registro
tests\smoke.ps1        teste de fumaca do motor
tools\                 geradores de icone e social preview
assets\                ícone e capa social
win11-context-menu.md  nota de design do menu do Windows 11
installer\             scripts do instalador
```

## Perguntas frequentes

**O VeloCopy é gratuito?** Sim. Licença MIT, gratuito para baixar e usar, com código-fonte no GitHub.

**Qual a diferença para a cópia do Explorer?** I/O direto, buffers alinhados ao setor, pipeline
paralelo de leitura e escrita, pool de workers, sem pré-análise, fila de transferências e
verificação opcional por xxHash64.

**Ele verifica as cópias?** Sim, quando ativado (`--verify` ou a caixa de verificação): tamanho +
xxHash64 da origem e do destino depois da cópia.

**Ele substitui ou apaga arquivos?** Mover apaga a origem só depois que a cópia termina (e da
verificação, quando ativada). Teste antes com uma pasta pequena.

## Contribuindo

Ideias, bugs e PRs são bem-vindos: veja [CONTRIBUTING.md](CONTRIBUTING.md) e [SECURITY.md](SECURITY.md)
para reportes de segurança. Veja [CHANGELOG.md](CHANGELOG.md) para o histórico de versões.

## Créditos

Desenvolvido em parceria com **SubQ Savant** (agente de IA da [Subquadratic](https://subq.ai)).

## Licença

[MIT](LICENSE) © Fand-labs

---

Parte da **[Fand-labs](https://github.com/Fand-labs)** — laboratório independente de software
open source que cria aplicativos desktop, utilitários para Windows, ferramentas de
monitoramento de hardware e recursos para desenvolvedores. Hub dos projetos:
[fand-labs.github.io/pt-BR](https://fand-labs.github.io/pt-BR/). Outros projetos:
[RedCore](https://github.com/Fand-labs/RedCore), [PowerControl](https://github.com/Fand-labs/PowerControl)
e [Net Speed Monitor](https://github.com/Fand-labs/NetSpeedMonitor).
