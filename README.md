# VeloCopy

[![Release](https://img.shields.io/github/v/release/Fand-labs/VeloCopy?color=e5484d)](https://github.com/Fand-labs/VeloCopy/releases)
[![License](https://img.shields.io/badge/license-MIT-e5484d)](LICENSE)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-23252a)](#requirements)
[![.NET](https://img.shields.io/badge/.NET-10-23252a)](https://dotnet.microsoft.com)

**English** · [Português (Brasil)](README.pt-BR.md)

<p align="center">
  <img src="assets/social-preview.png" alt="VeloCopy — fast file copy and transfer utility for Windows" width="800">
</p>

**VeloCopy is a free, open-source Windows file copy and transfer utility**: fast, direct and
minimal. It copies and moves files with direct I/O (no system cache), pipelines reads and writes
on separate threads, is tuned for SSD → HDD transfers, keeps a transfer queue, integrates with
the Explorer context menu, and can verify every copy with xxHash64.

Project page: **https://fand-labs.github.io/#velocopy**

## Features

- **Copy and move** as first-class actions; a move on the same volume is an instant rename.
- **Direct I/O** (`FILE_FLAG_NO_BUFFERING`) with sector-aligned buffers, a reader → writer
  pipeline on separate threads and a worker pool for many files — the same ideas as FastCopy.
- **SSD → HDD transfers**: checks whether source and destination share a disk and picks the
  flow strategy for each case.
- **Explorer context menu** (7-Zip style) and "Send To" shortcuts.
- **Compact GUI** that shows what is happening in real time (finished files, current file with
  %, speed).
- **Transfer queue**: enqueue copies and moves while another transfer runs.
- **No pre-scan**: copying starts immediately; progress and remaining time grow as files are
  discovered.
- **Cancel with options**: finish the current file and stop, stop now, or delete the partial.
- **Resume**: run again with "Overwrite" unchecked to skip files already copied.
- **Optional xxHash64 verification** after the copy (size + hash of source and destination).

## Requirements

- Windows 10/11 x64.
- No .NET installation needed for the release packages (self-contained single exe).

## Download

Packages on the [Releases](https://github.com/Fand-labs/VeloCopy/releases) page:

- **Portable**: extract `VeloCopy-0.2.0-portable.zip` and run `VeloCopy.exe` from any folder
  (a USB drive works). For the context menu: **⋯ → Install Explorer context menu**.
- **Installer**: extract `VeloCopy-0.2.0-installer.zip` and run `Instalar.cmd` (installs to
  `%LOCALAPPDATA%\Programs\VeloCopy`, no admin; adds a Start Menu shortcut, context menu and
  uninstall entry).

On Windows 11 the context menu entries appear under **"Show more options"** (classic menu).

Direct links for the current version (0.2.0):

| File | Download | SHA-256 |
|---|---|---|
| VeloCopy-0.2.0-portable.zip | [download](https://github.com/Fand-labs/VeloCopy/releases/download/v0.2.0/VeloCopy-0.2.0-portable.zip) | `e6ec7cff1d4ccc7d956c9866405d4a346263b7048f3877245f6a518f0cbcb89f` |
| VeloCopy-0.2.0-installer.zip | [download](https://github.com/Fand-labs/VeloCopy/releases/download/v0.2.0/VeloCopy-0.2.0-installer.zip) | `c05bef0483258c5b5d72c201d7134b316c0f62c6dee8b9197b380f8b930316a9` |

Verify before running:

```powershell
Get-FileHash .\VeloCopy-0.2.0-portable.zip -Algorithm SHA256
```

The executables are **not code-signed** yet (checked with `Get-AuthenticodeSignature`, status
`NotSigned`), so Windows SmartScreen may show a warning.

## Usage

**GUI**: drag files or folders (or use the buttons), choose the destination and click **Copy** or
**Move**.
**Queue**: the **Queue** button → add to queue (copy/move) while another transfer runs.
Minimizing sends the window to the system tray.

**Command line** (no window):

```
VeloCopy.exe --cli [--move] [--verify] [--no-overwrite] --to=DEST origin1 [origin2...]
```

Sample run of the 0.2.0 portable package (`--cli --verify`, 4.8 MB test file, paths shortened):

```
  +  C:\demo\src\notes.txt  15 B  0,0 MB/s  xxh64:c1b39fe32e4ddd20
  +  C:\demo\src\sample.bin  4,8 MB  57,0 MB/s  xxh64:38886c252c498dc0
RESULTADO: 2 arquivos, 1 pastas, 4,8 MB, 0 renomeados, 0 pulados, 0 erros, 0,1s (50,1 MB/s)
```

The command line output text is in Portuguese in version 0.2. Speed depends on the drives, file
sizes and data per file; this short run only shows the engine and verification work.

## Limits in v0.2

- No ACLs, alternate data streams or reparse points (junctions are skipped).
- Name collision: overwrite or skip only (no rename).
- Windows 11 context menu only in the classic menu (the top menu needs an MSIX package + COM
  server, see `win11-context-menu.md`).
- A source folder with the same name at the destination is merged.

## Roadmap

- [ ] v0.3: Windows 11 top context menu (MSIX + COM)
- [ ] Resume of an interrupted copy
- [ ] More collision options (rename, ask)
- [x] GitHub publication and releases

## Build and test

```
cd src
dotnet build -c Release
powershell -ExecutionPolicy Bypass -File ..\tests\smoke.ps1   # engine tests
powershell -ExecutionPolicy Bypass -File ..\build-release.ps1 # creates packages in dist\
```

Stack: C# / .NET 10 + WinForms (UI) with a Win32 P/Invoke I/O engine (`CreateFile`,
`ReadFile`/`WriteFile`, aligned buffers, reader → writer pipeline, worker pool).

## Project structure

```
src\
  CopyEngine.cs        copy/move engine (direct I/O, pipeline, workers)
  NativeIo.cs          kernel32 P/Invoke
  MainForm.cs          WinForms interface
  Theme.cs             colors and custom controls
  CliRunner.cs         --cli mode (headless)
  ShellIntegration.cs  context menu through the registry
tests\smoke.ps1        engine smoke test
tools\                 icon and social preview generators
assets\                icon and social preview
win11-context-menu.md  design note for the Windows 11 menu
installer\             installer scripts
```

## FAQ

**Is VeloCopy free?** Yes. MIT license, free to download and use, source code on GitHub.

**How is it different from Explorer copy?** Direct I/O, sector-aligned buffers, parallel
read/write pipeline, a worker pool, no pre-scan, a transfer queue and optional xxHash64
verification.

**Does it verify copies?** Yes, when enabled (`--verify` or the checkbox): size + xxHash64 of
source and destination after the copy.

**Does it replace or delete files?** Move deletes the source only after the copy completes
(and after verification when enabled). Test with a small folder first.

## Contributing

Ideas, bug reports and PRs are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md) and
[SECURITY.md](SECURITY.md) for vulnerability reports. See [CHANGELOG.md](CHANGELOG.md) for the
version history.

## Credits

Developed in partnership with **SubQ Savant** (AI agent from [Subquadratic](https://subq.ai)).

## License

[MIT](LICENSE) © Fand-labs

---

Part of **[Fand-labs](https://github.com/Fand-labs)** — an independent open-source software lab
building practical desktop applications, Windows utilities, hardware monitoring tools and
developer resources. Project hub: [fand-labs.github.io](https://fand-labs.github.io/). More
projects: [RedCore](https://github.com/Fand-labs/RedCore), [PowerControl](https://github.com/Fand-labs/PowerControl)
and [Net Speed Monitor](https://github.com/Fand-labs/NetSpeedMonitor).
