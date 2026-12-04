# Wagenheimer.MsxGraphics

🇺🇸 [Read in English](README.md)

**O chip de vídeo do MSX, decodificado em C# puro.** Você entrega os bytes que um cartucho deixou na VRAM e
recebe os pixels de volta, exatamente como o TMS9918 ou o V9938 desenhariam. Junto vêm as partes chatas,
mas indispensáveis, que todo extrator de MSX acaba escrevendo: RLE da Konami, empacotamento 4bpp, um leitor
de PNG rigoroso, patches IPS, imagens de disco MSX-DOS, binários BLOAD e um relatório offline bonito do que
saiu.

[![Build & test](https://github.com/wagenheimer/MsxGraphics/actions/workflows/ci.yml/badge.svg)](https://github.com/wagenheimer/MsxGraphics/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/wagenheimer/MsxGraphics)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)](#requisitos)

**Por que existe:** escrevi este código para tirar os gráficos do meu próprio cartucho de *King's Valley II*
para o [remake](https://github.com/wagenheimer/kings-valley-2). Aí comecei a reconstruir o
[King's Valley I](https://github.com/wagenheimer/kings-valley-1) e me peguei copiando o mesmo decodificador de
SCREEN 2 para um segundo repositório. Uma cópia é uma biblioteca; duas cópias são um bug esperando o dia em que
eu corrigir só uma delas. Então aqui está ela, sozinha. Todos os meus projetos MSX ficam em
[msx.wagenheimer.com](https://msx.wagenheimer.com/pt/).

> **Nada da Konami aqui.** Esta biblioteca não tem ROM, gráfico, tile nem byte de cartucho. Ela só sabe como o
> *hardware* lê a memória. Tudo o que ela decodifica vem de um cartucho seu, em tempo de execução, na sua
> máquina. Os testes usam apenas bytes sintéticos.

## O que ela faz

| Área | Tipo | O que você ganha |
| --- | --- | --- |
| **TMS9918 (MSX1)** | `Video.Tms9918` | SCREEN 2 com a máscara de endereço real dos registradores (os truques de espelhamento e "meio bitmap" saem certos), sprites modo 1 em 8×8 / 16×16, ampliação, early clock, Y que dá a volta, prioridade e o limite opcional de 4 sprites por linha; a paleta do MSX1. |
| **V9938 (MSX2)** | `Video.V9938Sprites` | Sprites modo 2 nos modos bitmap de 256 pixels: cor por linha, o bit `CC` que faz OR entre sprites sobrepostos, early clock e o limite de 8 por linha. |
| **Animação gravada** | `Video.NativeActorAnimation` | Um contrato JSON pequeno e validado para posições quadro a quadro e poses sem repetição, capturadas de uma execução real. |
| **RLE da Konami** | `Formats.KonamiRle` | O fluxo contagem/literal que muitos cartuchos da Konami usam nas telas, com limite de saída, para que um offset errado falhe em vez de comer memória. |
| **Empacotamento 4bpp** | `Formats.Packed4Bpp` | Dois índices de paleta por byte, nibble alto primeiro (o layout da SCREEN 5). |
| **Paleta sem perdas** | `Formats.PaletteIndexing` | RGBA → índice de paleta que **se recusa** a chutar a cor mais próxima. Se o pixel não está na paleta, você fica sabendo. |
| **Leitura de PNG** | `Formats.PngRgba` | Leitor de PNG rigoroso, só CPU (RGB/RGBA, todos os filtros, CRC conferido), para validar atlas extraídos sem GPU. |
| **Atlas** | `Formats.AtlasInventory` | Lê uma lista de atlas com três linhas por região e conta os pixels visíveis de cada uma, para pegar entradas vazias ou deslocadas. |
| **Patches IPS** | `Formats.IpsPatch` | Decodificador IPS com limites, registros RLE e o trailer opcional de tamanho final. Usado nos patches de tradução offline. |
| **Downloads fixados** | `Formats.VerifiedPatchArchive` | Baixa um pacote de patch só por HTTPS, confere o SHA-256 dele e da entrada que você precisa, e guarda em cache de forma atômica. |
| **Discos MSX-DOS** | `Disks.Fat12DiskImage` | Lê o diretório raiz de uma imagem `.dsk` FAT12 e segue a cadeia de clusters de cada arquivo; cadeias em loop ou fora da tabela são rejeitadas. |
| **Binários BLOAD** | `Formats.MsxBinaryFile` | Lê o cabeçalho `0xFE` (início, fim, execução) e carrega o conteúdo no endereço certo de um espaço de 64 KiB. |
| **Relatórios de extração** | `Reports.HtmlExtractionReport` | Uma página HTML autocontida e offline: prévias desenhadas a partir dos pixels empacotados, players de áudio, verificações e inventário de arquivos com SHA-256. Sem servidor, sem CDN, sem rastreamento. |
| **Encanamento** | `Extraction.GraphicsLayout`, `Extraction.ExtractionError` | Caminhos de saída seguros por jogo (`<raiz>/<jogo>/<variante>/Graphics`) e mensagens de erro estáveis, em inglês, para o usuário final. |

Todo decodificador é **puro**: entra byte, sai byte. Sem MonoGame, sem SkiaSharp, sem emulador, sem estado
global. Por isso ele funciona tão bem dentro de um jogo quanto numa ferramenta de linha de comando ou num teste.

## Começo rápido

```csharp
using Wagenheimer.MsxGraphics.Video;

// Um retrato de SCREEN 2: 16 KiB de VRAM e os oito primeiros registradores do VDP.
byte[] vram = File.ReadAllBytes("vram.bin");
byte[] registers = { 0x02, 0x60, 0x06, 0xFF, 0x03, 0x36, 0x07, 0x04 };

byte[] pixels = Tms9918.DecodeScreen2(vram, registers, resolveBackdrop: true);   // 256×192 índices de paleta
byte[] sprites = Tms9918.DecodeSprites(vram, registers);                        // 256×192, 0 = transparente

var (r, g, b) = Tms9918.Palette[pixels[0]];
```

Lendo arquivos de um disco MSX-DOS e carregando um binário na memória:

```csharp
using Wagenheimer.MsxGraphics.Disks;
using Wagenheimer.MsxGraphics.Formats;

var files = Fat12DiskImage.ReadRootFiles(File.ReadAllBytes("game.dsk"));   // nomes sem distinção de maiúsculas
var program = MsxBinaryFile.Parse(files["GAME.BIN"]);

var memory = new byte[0x10000];
program.LoadInto(memory);   // pronto para o seu Z80 em program.Execute
```

Transformando uma extração num relatório que se abre com dois cliques:

```csharp
using Wagenheimer.MsxGraphics.Reports;

var report = new ExtractionReportDocument { GameTitle = "My Game", Variant = "msx1", RomName = "game.rom", RomSha1 = sha1 };
report.Checks.Add(new("Title screen", "valid", "256×192, 16 colors"));
File.WriteAllText("Report/index.html", HtmlExtractionReport.Render(report));
```

## Quem usa

| Projeto | O que ele decodifica com esta biblioteca |
| --- | --- |
| [Remake do King's Valley II](https://github.com/wagenheimer/kings-valley-2) | Salas e sprites SCREEN 2 do MSX1, sprites modo 2 do MSX2, telas em RLE da Konami, atlas, o patch de tradução da FRS (IPS) e o relatório de extração. |
| [Reconstrução do King's Valley I](https://github.com/wagenheimer/kings-valley-1) | Salas em SCREEN 2, capturas do mapa e da abertura, e o disco expandido de 1988 (FAT12 + BLOAD). |
| [MSXScope / MsxAudio](https://github.com/wagenheimer/MsxAudio) | A biblioteca irmã para o som: emulação de PSG e SCC e extração de trilhas. |

## Requisitos

- **.NET 10** (`net10.0`). Nenhuma outra dependência.

## Instalação

Ainda não está no NuGet. Use como submódulo Git, do jeito que os dois jogos usam:

```bash
git submodule add https://github.com/wagenheimer/MsxGraphics.git lib/MsxGraphics
```

```xml
<ProjectReference Include="..\..\lib\MsxGraphics\src\Wagenheimer.MsxGraphics\Wagenheimer.MsxGraphics.csproj" />
```

## Compilar e testar

```bash
git clone https://github.com/wagenheimer/MsxGraphics.git
cd MsxGraphics
dotnet test MsxGraphics.slnx
```

Os testes montam a própria VRAM, os discos, os PNGs e os patches byte a byte. Nunca precisam de ROM.

## Regras de projeto

1. **Significado de hardware, não de jogo.** O decodificador conhece registradores e linhas de endereço. Qual sala,
   qual pirâmide, qual herói: isso é do jogo que o chama.
2. **Falhar alto.** Fluxo truncado, cor fora da paleta, cadeia de disco em loop, patch grande demais: tudo lança
   `InvalidDataException` com uma mensagem clara. Pixel errado que parece certo é o pior bug que existe.
3. **Tudo com limite.** Todo leitor tem um teto de tamanho, para que um offset errado não aloque gigabytes.
4. **A entrada não é tocada.** Os decodificadores devolvem arrays novos e nunca escrevem no que você passou.
5. **Referências com crédito.** O decodificador do TMS9918 segue o comportamento documentado do openMSX e diz isso
   no código; é uma implementação independente.

## Próximos passos

- **Motor de comandos do V9938** (HMMC, LMMM, HMMM e companhia) e **decodificação das SCREEN 5/8**, que hoje
  moram dentro do extrator do King's Valley II, para que outros jogos MSX2 possam desenhar as próprias telas.
- Modos de padrão **SCREEN 1 e SCREEN 4**.
- **Pacote NuGet** quando a API se assentar nos dois jogos.

## Licença

MIT, veja [LICENSE](LICENSE). Os jogos de MSX, seus gráficos e seus nomes pertencem aos seus autores; nada disso
está incluído nem é necessário aqui.
