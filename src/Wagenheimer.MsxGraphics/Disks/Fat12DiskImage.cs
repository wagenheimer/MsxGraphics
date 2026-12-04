using System.Buffers.Binary;
using System.Text;

namespace Wagenheimer.MsxGraphics.Disks;

/// <summary>
/// Read-only reader for the root directory of an MSX-DOS FAT12 disk image (.dsk). It reads the
/// boot-sector geometry, follows each file's cluster chain and returns the files by 8.3 name.
/// Every offset is bounds-checked; cyclic or out-of-table chains are rejected instead of looping.
/// Subdirectories, volume labels and deleted entries are skipped.
/// </summary>
public static class Fat12DiskImage
{
    public const int SectorSize = 512;

    public static IReadOnlyDictionary<string, byte[]> ReadRootFiles(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Length < SectorSize) throw new InvalidDataException("The disk image is smaller than one sector.");
        int sector = Word(image, 11), clusterSectors = image[13], reserved = Word(image, 14), fats = image[16];
        int entries = Word(image, 17), fatSectors = Word(image, 22);
        if (sector != SectorSize || clusterSectors == 0 || fats is < 1 or > 2 || reserved < 1 || fatSectors < 1 || entries < 1)
            throw new InvalidDataException("Invalid FAT12 geometry.");
        int root = (reserved + fats * fatSectors) * sector;
        int data = root + ((entries * 32 + sector - 1) / sector) * sector;
        int clusterBytes = clusterSectors * sector;
        int fatEnd = (reserved + fatSectors) * sector;
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < entries; i++)
        {
            int at = root + i * 32;
            if (at + 32 > image.Length) throw new InvalidDataException("Truncated disk directory.");
            if (image[at] == 0) break;
            if (image[at] == 229 || (image[at + 11] & 0x18) != 0) continue;
            string stem = Encoding.ASCII.GetString(image, at, 8).TrimEnd(), ext = Encoding.ASCII.GetString(image, at + 8, 3).TrimEnd();
            string name = stem + (ext.Length > 0 ? "." + ext : "");
            if (name.Length == 0 || name.IndexOfAny(['/', '\\', ':']) >= 0) throw new InvalidDataException("Invalid disk filename.");
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(at + 28, 4));
            if (length > image.Length) throw new InvalidDataException("Invalid disk file length.");
            byte[] contents = new byte[(int)length];
            int written = 0, cluster = Word(image, at + 26);
            var visited = new HashSet<int>();
            while (written < contents.Length)
            {
                int source = data + (cluster - 2) * clusterBytes;
                if (cluster < 2 || cluster >= 0xff0 || !visited.Add(cluster) || source < 0 || source + clusterBytes > image.Length)
                    throw new InvalidDataException("Invalid or cyclic FAT12 cluster chain.");
                int count = Math.Min(clusterBytes, contents.Length - written);
                image.AsSpan(source, count).CopyTo(contents.AsSpan(written));
                written += count;
                int fat = reserved * sector + cluster * 3 / 2;
                if (fat + 2 > fatEnd) throw new InvalidDataException("FAT12 cluster exceeds its table.");
                int next = Word(image, fat);
                cluster = (cluster & 1) == 0 ? next & 0xfff : next >> 4;
            }
            if (!files.TryAdd(name, contents)) throw new InvalidDataException("Duplicate disk filename.");
        }
        return files;
    }

    private static int Word(byte[] b, int p) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(p, 2));
}
