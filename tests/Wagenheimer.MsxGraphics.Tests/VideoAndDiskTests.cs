using System.Text;
using Wagenheimer.MsxGraphics.Disks;
using Wagenheimer.MsxGraphics.Imaging;
using Wagenheimer.MsxGraphics.Video;

namespace Wagenheimer.MsxGraphics.Tests;

public sealed class VideoAndDiskTests
{
    // SCREEN 2 with the usual BIOS layout: names at 0x1800, patterns at 0x0000, colors at 0x2000.
    private static readonly byte[] Screen2Registers = { 0x02, 0x60, 0x06, 0xFF, 0x03, 0x36, 0x07, 0x04 };

    [Fact]
    public void Screen2UsesForegroundAndBackgroundNibblesPerPatternRow()
    {
        var vram = new byte[0x4000];
        vram[0x1800] = 1;                 // top-left cell uses pattern 1
        vram[0x0008] = 0b1000_0001;       // pattern 1, row 0: leftmost and rightmost pixels set
        vram[0x2008] = 0xA5;              // foreground 10, background 5
        byte[] pixels = Tms9918.DecodeScreen2(vram, Screen2Registers);
        Assert.Equal(256 * 192, pixels.Length);
        Assert.Equal(new byte[] { 10, 5, 5, 5, 5, 5, 5, 10 }, pixels[..8]);
        Assert.Equal(0, pixels[256]); // row 1 of the same pattern is empty and color 0
    }

    [Fact]
    public void Screen2CanResolveColorZeroToTheBackdropRegister()
    {
        byte[] pixels = Tms9918.DecodeScreen2(new byte[0x4000], Screen2Registers, resolveBackdrop: true);
        Assert.All(pixels, pixel => Assert.Equal(4, pixel));
    }

    [Fact]
    public void Screen2RejectsShortVram()
    {
        Assert.Throws<ArgumentException>(() => Tms9918.DecodeScreen2(new byte[0x3FFF], Screen2Registers));
    }

    [Fact]
    public void SpriteRegionDrawsAnIsolatedEightByEightSprite()
    {
        var vram = new byte[0x4000];
        vram[0x3800 + 8 * 2] = 0xFF;      // pattern 2, top row fully set
        byte[] attributes = { 9, 16, 2, 15 }; // Y+1 = 10, X = 16, pattern 2, white
        byte[] region = Tms9918.DecodeSpriteRegion(vram, Screen2Registers, attributes, 16, 10, 8, 2);
        Assert.Equal(Enumerable.Repeat((byte)15, 8), region[..8]);
        Assert.All(region[8..], pixel => Assert.Equal(0, pixel));
    }

    [Fact]
    public void ConnectedBlackIsRemovedButEnclosedBlackStays()
    {
        // 3x3: white ring around a black center, black outside corner pixel at (0,0) touches the edge.
        byte[] rgba = new byte[3 * 3 * 4];
        for (int i = 0; i < 9; i++) { rgba[i * 4] = rgba[i * 4 + 1] = rgba[i * 4 + 2] = 255; rgba[i * 4 + 3] = 255; }
        void Black(int index) { rgba[index * 4] = rgba[index * 4 + 1] = rgba[index * 4 + 2] = 0; }
        Black(0); Black(4);
        byte[] result = SpriteBackdrop.RemoveConnectedBlack(rgba, 3, 3);
        Assert.Equal(0, result[3]);        // edge black is now transparent
        Assert.Equal(255, result[4 * 4 + 3]); // enclosed black remains opaque
        Assert.Equal(255, rgba[3]);        // the input is not modified
    }

    [Fact]
    public void Fat12ReaderFollowsClusterChainsAcrossClusters()
    {
        byte[] content = Enumerable.Range(0, 600).Select(i => (byte)i).ToArray();
        byte[] image = Disk(("GAME", "USR", content), ("README", "", Encoding.ASCII.GetBytes("hi")));
        var files = Fat12DiskImage.ReadRootFiles(image);
        Assert.Equal(content, files["game.usr"]);
        Assert.Equal("hi", Encoding.ASCII.GetString(files["README"]));
    }

    [Fact]
    public void Fat12ReaderRejectsCyclicChainsAndBadGeometry()
    {
        byte[] image = Disk(("LOOP", "BIN", new byte[1500]));
        SetFat(image, 2, 2); // cluster 2 points back to itself
        Assert.Throws<InvalidDataException>(() => Fat12DiskImage.ReadRootFiles(image));
        byte[] broken = Disk(("A", "", new byte[1]));
        broken[12] = 0; // sector size 0 (512 = 0x0200, high byte)
        Assert.Throws<InvalidDataException>(() => Fat12DiskImage.ReadRootFiles(broken));
    }

    // A minimal 360 KiB-style layout: 1 reserved sector, 2 FATs of 2 sectors, 112 root entries, 1 sector per cluster.
    private static byte[] Disk(params (string Stem, string Ext, byte[] Data)[] files)
    {
        const int sector = 512, reserved = 1, fats = 2, fatSectors = 2, entries = 112;
        byte[] image = new byte[200 * sector];
        image[11] = 0; image[12] = 2; image[13] = 1; image[14] = reserved; image[16] = fats;
        image[17] = entries; image[22] = fatSectors;
        int root = (reserved + fats * fatSectors) * sector, data = root + entries * 32;
        int cluster = 2;
        for (int f = 0; f < files.Length; f++)
        {
            var (stem, ext, bytes) = files[f];
            int entry = root + f * 32;
            Encoding.ASCII.GetBytes(stem.PadRight(8)).CopyTo(image, entry);
            Encoding.ASCII.GetBytes(ext.PadRight(3)).CopyTo(image, entry + 8);
            image[entry + 26] = (byte)cluster;
            BitConverter.GetBytes((uint)bytes.Length).CopyTo(image, entry + 28);
            int clusters = Math.Max(1, (bytes.Length + sector - 1) / sector);
            for (int c = 0; c < clusters; c++)
            {
                int current = cluster + c;
                bytes.AsSpan(c * sector, Math.Min(sector, bytes.Length - c * sector)).CopyTo(image.AsSpan(data + (current - 2) * sector));
                SetFat(image, current, c == clusters - 1 ? 0xFFF : current + 1);
            }
            cluster += clusters;
        }
        return image;
    }

    private static void SetFat(byte[] image, int cluster, int value)
    {
        int at = 512 + cluster * 3 / 2;
        if ((cluster & 1) == 0) { image[at] = (byte)value; image[at + 1] = (byte)((image[at + 1] & 0xF0) | (value >> 8)); }
        else { image[at] = (byte)((image[at] & 0x0F) | (value << 4)); image[at + 1] = (byte)(value >> 4); }
    }
}
