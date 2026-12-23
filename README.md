# VeloCopy

[![Release](https://img.shields.io/github/v/release/Fand-labs/VeloCopy?color=e5484d)](https://github.com/Fand-labs/VeloCopy/releases)
[![License](https://img.shields.io/github/license/Fand-labs/VeloCopy?color=e5484d)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-23252a)](#)
[![.NET](https://img.shields.io/badge/.NET-10-23252a)](https://dotnet.microsoft.com)

<p align="center">
  <img src="docs/assets/social-preview.png" alt="VeloCopy" width="800">
</p>

Utilitário de **copiar e mover** arquivos para Windows: rápido, direto e minimalista.

- **Copiar e mover** como ações de primeira classe
- **Menu de contexto do Explorer** (estilo 7-Zip) e atalhos em "Enviar para"
- **GUI enxuta** que mostra o que está acontecendo em tempo real (arquivos concluídos, arquivo atual com %, velocidade)
- **Fila de transferências** (pode enfileirar cópias/movimentos)
- **Sem pré-análise**: começa a copiar imediatamente, o progresso cresce conforme descobre
- **Tempo restante inferido aos poucos** (sem varrer tudo antes) e lista ao vivo: arquivos em andamento com % + concluídos
- **Cancelar com opções**: terminar o arquivo atual e parar, parar agora, ou apagar o parcial
- **Retomada**: rodar de novo com "Sobrescrever" desmarcado pula o que já foi copiado
- **Otimizado para SSD → HDD**: I/O sem cache do sistema, leitura/escrita em paralelo, buffers grandes
- **Mover no mesmo disco = rename instantâneo**
- **Verificação opcional por xxHash64** depois da cópia

## Stack

C# / .NET 10 + WinForms (UI) com motor de I/O em Win32 via P/Invoke.

O motor usa as mesmas ideias do FastCopy: `CreateFile` com `FILE_FLAG_NO_BUFFERING`,
`ReadFile`/`WriteFile` com buffers alinhados ao setor, pipeline leitor→escritor em
threads separadas e pool de workers para muitos arquivos ao mesmo tempo.

## Baixar e usar

Site do projeto: https://fand-labs.github.io/VeloCopy/

Downloads prontos: **[Releases](https://github.com/Fand-labs/VeloCopy/releases)**

**Portátil** (não instala nada):

1. Baixe `VeloCopy-0.2.0-portable.zip` na seção *Releases*
2. Extraia o `VeloCopy.exe` em qualquer pasta (pendrive também funciona)
3. Rode o exe. Quer o menu de contexto? **⋯ → Instalar menu de contexto do Explorer**

**Instalador**:

1. Baixe `VeloCopy-0.2.0-installer.zip` e extraia
2. Rode `Instalar.cmd` (instala em `%LOCALAPPDATA%\Programs\VeloCopy`, sem admin)
3. Cria atalho no Menu Iniciar, menu de contexto e entrada de desinstalação

No Windows 11 os itens do menu de contexto aparecem em **"Mostrar mais opções"** (menu clássico).

## Usar

**GUI**: arraste arquivos/pastas (ou botões), escolha o destino e clique **Copiar** ou **Mover**.
**Fila**: botão **Fila** → adicionar à fila (copiar/mover) enquanto outra transferência roda.
Minimizar manda para a bandeja do sistema.

**Linha de comando** (sem janela):

```
VeloCopy.exe --cli [--move] [--verify] [--no-overwrite] --to=DESTINO origem1 [origem2...]
```

## Desenvolver

```
cd src
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File ..\tests\smoke.ps1   # testes do motor
powershell -ExecutionPolicy Bypass -File ..\build-release.ps1 # gera os pacotes em dist\
```

## Publicando no GitHub (Releases)

1. Crie o repositório no GitHub (`git remote add origin https://github.com/USUARIO/VeloCopy.git`)
2. `git push -u origin main`
3. No site: **Releases → Draft a new release**, tag `v0.2.0`
4. Anexe os arquivos de `dist\` (`VeloCopy-0.2.0-portable.zip` e `VeloCopy-0.2.0-installer.zip`)
5. Descreva a versão e publique. Os binários grandes ficam nos *assets* da Release, não no repositório.

## Limitações da v0.2

- Sem ACL / streams alternativos / pontos de reparse (junctions são pulados)
- Colisão de nomes: só sobrescrever ou pular (sem renomear)
- Integração de menu no Win11 apenas no menu clássico (o menu principal exige pacote MSIX + COM, ver `docs/win11-context-menu.md`)
- Pasta de origem com mesmo nome no destino é mesclada

## Roadmap

- [ ] v0.3: menu no topo do Windows 11 (MSIX + COM)
- [ ] Retomada de cópia interrompida
- [ ] Mais opções de colisão (renomear, perguntar)
- [ ] Publicação no GitHub

---

Desenvolvido em parceria com **SubQ Savant** (agente de IA da [Subquadratic](https://subq.ai)).

## Licença

[MIT](LICENSE) © Fand-labs

## Contribuindo

Ideias, bugs e PRs são bem-vindos: veja [CONTRIBUTING.md](CONTRIBUTING.md).
