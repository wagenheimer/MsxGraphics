using System.Buffers.Binary;
using System.IO.Compression;
using Wagenheimer.MsxGraphics.Extraction;
using Wagenheimer.MsxGraphics.Formats;

namespace Wagenheimer.MsxGraphics.Tests;

public sealed class FormatTests
{
    [Fact]
    public void KonamiRleExpandsRunsAndLiteralsUntilTheTerminator()
    {
        byte[] stream = { 9, 0x03, 0x07, 0x82, 0xAA, 0xBB, 0x00 };
        Assert.Equal(new byte[] { 7, 7, 7, 0xAA, 0xBB }, KonamiRle.Decode(stream, 1, 5));
    }

    [Fact]
    public void KonamiRleRejectsOverflowMissingTerminatorAndShortOutput()
    {
        Assert.Throws<InvalidDataException>(() => KonamiRle.Decode(new byte[] { 0x05, 1, 0 }, 0, 4));
        Assert.Throws<InvalidDataException>(() => KonamiRle.Decode(new byte[] { 0x02, 1 }, 0, 2));
        Assert.Throws<InvalidDataException>(() => KonamiRle.Decode(new byte[] { 0x02, 1, 0 }, 0, 3));
    }

    [Fact]
    public void Packed4BppRoundTripsOddPixelCountsHighNibbleFirst()
    {
        byte[] pixels = { 1, 15, 0, 9, 4 };
        byte[] packed = Packed4Bpp.Pack(pixels);
        Assert.Equal(new byte[] { 0x1F, 0x09, 0x40 }, packed);
        Assert.Equal(pixels, Packed4Bpp.Unpack(packed, pixels.Length));
        Assert.Throws<ArgumentOutOfRangeException>(() => Packed4Bpp.Pack(new byte[] { 16 }));
        Assert.Throws<InvalidDataException>(() => Packed4Bpp.Unpack(packed, 8));
    }

    [Fact]
    public void PaletteIndexingIsLosslessAndNeverGuessesANearestColor()
    {
        var palette = Enumerable.Range(0, 16).Select(i => ((byte)(i * 16), (byte)i, (byte)0)).ToArray();
        byte[] rgba = { 0, 0, 0, 0, 32, 2, 0, 255 };
        Assert.Equal(new byte[] { 0, 2 }, PaletteIndexing.FromRgba(rgba, palette, transparentZero: true));
        Assert.Throws<InvalidDataException>(() => PaletteIndexing.FromRgba(new byte[] { 33, 2, 0, 255 }, palette, false));
        Assert.Throws<InvalidDataException>(() => PaletteIndexing.FromRgba(new byte[] { 32, 2, 0, 128 }, palette, false));
    }

    [Fact]
    public void PngReaderDecodesFilteredRgbAndCountsVisiblePixels()
    {
        byte[] png = Png(2, 2, colorType: 6, rows: new byte[][]
        {
            new byte[] { 0, 255, 0, 0, 255, 0, 0, 0, 0 },
            new byte[] { 2, 0, 255, 0, 0, 0, 0, 0, 255 },
        });
        var image = PngRgba.Decode(png);
        Assert.Equal((2, 2), (image.Width, image.Height));
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 0, 0, 0, 255, 255, 0, 255, 0, 0, 0, 255 }, image.Pixels);
        Assert.Equal(3, image.VisiblePixels(0, 0, 2, 2));
        Assert.Throws<InvalidDataException>(() => image.VisiblePixels(1, 1, 2, 2));
    }

    [Fact]
    public void PngReaderRejectsAChecksumMismatch()
    {
        byte[] png = Png(1, 1, colorType: 2, rows: new byte[][] { new byte[] { 0, 1, 2, 3 } });
        png[^5] ^= 0xFF; // corrupt the IEND checksum
        Assert.Throws<InvalidDataException>(() => PngRgba.Decode(png));
    }

    [Fact]
    public void MsxBinaryFileParsesTheBloadHeaderAndLoadsAtItsAddress()
    {
        byte[] file = { 0xFE, 0x00, 0x90, 0x02, 0x90, 0x00, 0x90, 1, 2, 3 };
        var binary = MsxBinaryFile.Parse(file);
        Assert.Equal((0x9000, 0x9002, 0x9000), (binary.Start, binary.End, binary.Execute));
        var memory = new byte[0x10000];
        binary.LoadInto(memory);
        Assert.Equal(new byte[] { 1, 2, 3 }, memory[0x9000..0x9003]);
        Assert.Equal(binary.Data, MsxBinaryFile.Parse(file.Append((byte)0x1A).ToArray()).Data);
        Assert.Throws<InvalidDataException>(() => MsxBinaryFile.Parse(file[..9]));
        Assert.Throws<InvalidDataException>(() => MsxBinaryFile.Parse(new byte[] { 0xFD, 0, 0, 0, 0, 0, 0, 0 }));
    }

    [Fact]
    public void GraphicsLayoutBuildsTheSharedCollectionPathAndRejectsUnsafeIds()
    {
        string root = Path.GetFullPath("collection");
        Assert.Equal(Path.Combine(root, "kings-valley-2", "msx2", "Graphics"), GraphicsLayout.GetRoot(root, "kings-valley-2", "msx2"));
        Assert.Throws<ArgumentException>(() => GraphicsLayout.GetRoot(root, "../escape", "msx2"));
        Assert.Throws<ArgumentException>(() => GraphicsLayout.GetRoot(root, "Game", "msx2"));
    }

    internal static byte[] Png(int width, int height, byte colorType, byte[][] rows)
    {
        using var output = new MemoryStream();
        output.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; header[9] = colorType;
        Chunk(output, "IHDR", header);
        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
            foreach (byte[] row in rows) zlib.Write(row);
        Chunk(output, "IDAT", raw.ToArray());
        Chunk(output, "IEND", Array.Empty<byte>());
        return output.ToArray();
    }

    private static void Chunk(Stream output, string type, byte[] payload)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, payload.Length);
        output.Write(length);
        byte[] body = System.Text.Encoding.ASCII.GetBytes(type).Concat(payload).ToArray();
        output.Write(body);
        uint crc = 0xffffffff;
        foreach (byte value in body)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320 : crc >> 1;
        }
        var check = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(check, ~crc);
        output.Write(check);
    }
}
