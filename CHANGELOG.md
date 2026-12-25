# Changelog

## [0.2.0] — 23/12/2026

First public release of VeloCopy — fast file copy and move for Windows.

### Engine
- Direct I/O: `CreateFile` with `FILE_FLAG_NO_BUFFERING`, `ReadFile`/`WriteFile` with
  sector-aligned buffers.
- Reader → writer pipeline on separate threads and a worker pool for many files at once
  (same ideas as FastCopy).
- No pre-scan: copying starts immediately; progress and remaining time are inferred as files
  are discovered.
- Same-disk and cross-disk flow strategies; a move on the same volume is an instant rename.

### Interface
- Compact WinForms GUI (graphite/red) with live progress: finished files, current file with %,
  speed and remaining-time estimate.
- Copy and move as first-class actions.
- Transfer queue: enqueue copies and moves while another transfer runs.
- Cancel options: finish the current file and stop, stop now, or delete the partial file.
- Resume: running again with "Overwrite" unchecked skips files already copied.
- Minimize to the system tray.

### Integration
- Explorer context menu (classic registry verbs, 7-Zip style) and "Send To" shortcuts.
- On Windows 11 the entries appear under "Show more options".
- Command line mode: `VeloCopy.exe --cli [--move] [--verify] [--no-overwrite] --to=DEST origin...`.

### Verification and packaging
- Optional xxHash64 verification after copy (size + hash of source and destination).
- Self-contained single-exe packages: `VeloCopy-0.2.0-portable.zip` and
  `VeloCopy-0.2.0-installer.zip` (installer to `%LOCALAPPDATA%\Programs\VeloCopy`, no admin).
- SHA-256 checksums published in `docs/SHA256SUMS.txt`.

### Known limits
- No ACLs, alternate data streams or reparse points (junctions are skipped).
- Name collision: overwrite or skip only (no rename).
- Windows 11 top context menu not yet supported (planned for v0.3, needs MSIX + COM).
