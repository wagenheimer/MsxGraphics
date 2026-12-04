using System.Buffers.Binary;

namespace Wagenheimer.MsxGraphics.Formats;

/// <summary>
/// An MSX-BASIC <c>BLOAD</c> binary: header byte <c>0xFE</c>, then little-endian start, end and
/// execution addresses, then <c>end - start + 1</c> bytes. Some disks pad the file with one extra
/// trailing byte, which is accepted and ignored.
/// </summary>
public sealed record MsxBinaryFile(int Start, int End, int Execute, byte[] Data)
{
    public const byte Header = 0xFE;

    public static MsxBinaryFile Parse(ReadOnlySpan<byte> file)
    {
        if (file.Length < 7 || file[0] != Header) throw new InvalidDataException("Invalid MSX binary header.");
        int start = BinaryPrimitives.ReadUInt16LittleEndian(file[1..]);
        int end = BinaryPrimitives.ReadUInt16LittleEndian(file[3..]);
        int execute = BinaryPrimitives.ReadUInt16LittleEndian(file[5..]);
        int length = end - start + 1;
        if (end < start || file.Length < length + 7 || file.Length > length + 8)
            throw new InvalidDataException("Invalid MSX binary load bounds.");
        return new(start, end, execute, file.Slice(7, length).ToArray());
    }

    /// <summary>Copies the payload to its load address in a 64 KiB address space.</summary>
    public void LoadInto(Span<byte> memory)
    {
        if (memory.Length < 0x10000) throw new ArgumentException("Expected a 64 KiB address space.", nameof(memory));
        Data.CopyTo(memory[Start..]);
    }
}
