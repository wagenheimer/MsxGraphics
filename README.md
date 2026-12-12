# Wagenheimer.MsxGraphics

[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=000000)](https://buymeacoffee.com/wagenheimer)

🇧🇷 [Leia em português](README.pt-BR.md)

**The MSX video chip, decoded in plain C#.** Give it the bytes a cartridge left in VRAM and it gives you
pixels back, exactly as the TMS9918 or the V9938 would have drawn them. Plus the dull but vital
parts every MSX extractor ends up writing: Konami RLE, 4bpp packing, a strict PNG reader, IPS patches,
MSX-DOS disk images, BLOAD binaries and a good-looking offline report of what came out.

[![Build & test](https://github.com/wagenheimer/MsxGraphics/actions/workflows/ci.yml/badge.svg)](https://github.com/wagenheimer/MsxGraphics/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/wagenheimer/MsxGraphics)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)](#requirements)

**Why it exists:** I wrote this code to pull the graphics out of my own *King's Valley II* cartridge for the
[remake](https://github.com/wagenheimer/kings-valley-2). Then I started rebuilding
[King's Valley I](https://github.com/wagenheimer/kings-valley-1) and caught myself copying the same SCREEN 2
decoder into a second repository. One copy is a library; two copies are a bug waiting for the day I fix
only one of them. So here it is, on its own. All my MSX projects live at
[msx.wagenheimer.com](https://msx.wagenheimer.com/).

> **No Konami content here.** This library contains no ROM, no graphics, no tiles and no cartridge bytes.
> It only knows how the *hardware* reads memory. Everything it decodes comes from a cartridge you own,
> at run time, on your machine. The tests use synthetic bytes only.

## What it does

| Area | Type | What you get |
| --- | --- | --- |
| **TMS9918 (MSX1)** | `Video.Tms9918` | SCREEN 2 decoding with the real register address masking (so mirrored and "half-bitmap" tricks come out right), sprite mode 1 with 8×8 / 16×16, magnification, early clock, Y wrap, priority and the optional 4-sprites-per-line limit; the MSX1 palette. |
| **V9938 (MSX2)** | `Video.V9938Sprites` | Sprite mode 2 for the 256-pixel bitmap modes: per-line colors, the `CC` bit that ORs overlapping sprites, early clock and the 8-per-line limit. |
| **Recorded animation** | `Video.NativeActorAnimation` | A small, validated JSON contract for frame-by-frame actor positions and deduplicated poses captured from a real run. |
| **Konami RLE** | `Formats.KonamiRle` | The count/literal stream many Konami cartridges use for screens, with hard output limits so a bad offset fails instead of eating memory. |
| **4bpp packing** | `Formats.Packed4Bpp` | Two palette indices per byte, high nibble first (the SCREEN 5 layout). |
| **Lossless palette mapping** | `Formats.PaletteIndexing` | RGBA → palette index that **refuses** to guess a nearest color. If a pixel is not in the palette, you hear about it. |
| **PNG reading** | `Formats.PngRgba` | A strict, CPU-only PNG reader (RGB/RGBA, every filter, CRC checked) for validating extracted atlases without a GPU. |
| **Atlases** | `Formats.AtlasInventory` | Reads a three-line-per-region atlas list and counts visible pixels per region, to catch blank or shifted entries. |
| **IPS patches** | `Formats.IpsPatch` | Bounded IPS decoder with RLE records and the optional final-size trailer. Used for offline translation patches. |
| **Pinned downloads** | `Formats.VerifiedPatchArchive` | Fetches a patch archive over HTTPS only, checks its SHA-256 and the SHA-256 of the entry you need, and caches it atomically. |
| **MSX-DOS disks** | `Disks.Fat12DiskImage` | Reads the root directory of a FAT12 `.dsk` image and follows each cluster chain; cyclic or out-of-table chains are rejected. |
| **BLOAD binaries** | `Formats.MsxBinaryFile` | Parses the `0xFE` header (start, end, exec) and loads the payload at its address in a 64 KiB space. |
| **Extraction reports** | `Reports.HtmlExtractionReport` | One self-contained, offline HTML page: previews drawn from packed pixels, audio players, checks, file inventory with SHA-256. No web server, no CDN, no tracking. |
| **Plumbing** | `Extraction.GraphicsLayout`, `Extraction.ExtractionError` | Safe per-game output paths (`<root>/<game>/<variant>/Graphics`) and stable English error messages for end users. |

Every decoder is **pure**: bytes in, bytes out. No MonoGame, no SkiaSharp, no emulator, no global state.
That makes it as happy inside a game as inside a command-line tool or a test.

## Quick start

```csharp
using Wagenheimer.MsxGraphics.Video;

// A SCREEN 2 snapshot: 16 KiB of VRAM and the first eight VDP registers.
byte[] vram = File.ReadAllBytes("vram.bin");
byte[] registers = { 0x02, 0x60, 0x06, 0xFF, 0x03, 0x36, 0x07, 0x04 };

byte[] pixels = Tms9918.DecodeScreen2(vram, registers, resolveBackdrop: true);   // 256×192 palette indices
byte[] sprites = Tms9918.DecodeSprites(vram, registers);                        // 256×192, 0 = transparent

var (r, g, b) = Tms9918.Palette[pixels[0]];
```

Reading files from an MSX-DOS disk and loading a binary into memory:

```csharp
using Wagenheimer.MsxGraphics.Disks;
using Wagenheimer.MsxGraphics.Formats;

var files = Fat12DiskImage.ReadRootFiles(File.ReadAllBytes("game.dsk"));   // names are case-insensitive
var program = MsxBinaryFile.Parse(files["GAME.BIN"]);

var memory = new byte[0x10000];
program.LoadInto(memory);   // ready for your Z80 at program.Execute
```

Turning an extraction into a report someone can open with a double click:

```csharp
using Wagenheimer.MsxGraphics.Reports;

var report = new ExtractionReportDocument { GameTitle = "My Game", Variant = "msx1", RomName = "game.rom", RomSha1 = sha1 };
report.Checks.Add(new("Title screen", "valid", "256×192, 16 colors"));
File.WriteAllText("Report/index.html", HtmlExtractionReport.Render(report));
```

## Who uses it

| Project | What it decodes with this library |
| --- | --- |
| [King's Valley II remake](https://github.com/wagenheimer/kings-valley-2) | MSX1 SCREEN 2 rooms and sprites, MSX2 mode-2 sprites, Konami RLE screens, atlases, the FRS translation patch (IPS) and the extraction report. |
| [King's Valley I reconstruction](https://github.com/wagenheimer/kings-valley-1) | SCREEN 2 rooms, the world map and title captures, the 1988 expanded disk (FAT12 + BLOAD). |
| [MSXScope / MsxAudio](https://github.com/wagenheimer/MsxAudio) | The sister library for sound: PSG and SCC emulation and soundtrack extraction. |

## Requirements

- **.NET 10** (`net10.0`). No other dependency.

## Install

The library is not on NuGet yet. Use it as a Git submodule, the way the two games do:

```bash
git submodule add https://github.com/wagenheimer/MsxGraphics.git lib/MsxGraphics
```

```xml
<ProjectReference Include="..\..\lib\MsxGraphics\src\Wagenheimer.MsxGraphics\Wagenheimer.MsxGraphics.csproj" />
```

## Build and test

```bash
git clone https://github.com/wagenheimer/MsxGraphics.git
cd MsxGraphics
dotnet test MsxGraphics.slnx
```

The tests build their own VRAM, disks, PNGs and patches byte by byte. They never need a ROM.

## Design rules

1. **Hardware meaning, not game meaning.** A decoder knows registers and address lines. Which room, which
   pyramid or which hero belongs to the game that calls it.
2. **Fail loudly.** Truncated streams, unknown palette colors, cyclic disk chains, oversized patches: all
   throw `InvalidDataException` with a clear message. A wrong pixel that looks right is the worst bug.
3. **Bounded everything.** Every reader has a size limit, so a bad offset cannot allocate gigabytes.
4. **Inputs stay untouched.** Decoders return new arrays and never write to what you passed in.
5. **References are credited.** The TMS9918 decoder follows openMSX's documented behavior and says so in
   the source; it is an independent implementation.

## Roadmap

- **V9938 command engine** (HMMC, LMMM, HMMM and friends) and **SCREEN 5/8 bitmap decoding**, now living inside the
  King's Valley II extractor, so other MSX2 games can render their own screens.
- **SCREEN 1 and SCREEN 4** pattern modes.
- **NuGet package** once the API has settled across both games.

## License

MIT, see [LICENSE](LICENSE). MSX games, their graphics and their names belong to their authors; none of
that is included or needed here.
