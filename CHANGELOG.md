# Changelog

All notable changes to this library are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [1.0.0] - 2026-12-04

### Added
- First standalone release, split from the King's Valley II remake with its history.
- `Disks.Fat12DiskImage`: MSX-DOS FAT12 root-directory reader, generalized from the King's Valley I
  expanded-disk reader.
- `Formats.MsxBinaryFile`: BLOAD (`0xFE`) binary parsing and loading.
- Synthetic-byte tests for SCREEN 2, sprites, Konami RLE, 4bpp packing, palette mapping, PNG reading,
  FAT12, BLOAD, IPS, sprite backdrops, recorded animation and the HTML report.
