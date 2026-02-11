using System.Globalization;
using System.Text;
using ImageSorter.Core.Interfaces;
using ImageSorter.Core.Models;

namespace ImageSorter.Infrastructure.Exif;

public sealed class ExifReader : IExifReader
{
    private const ushort TypeAscii = 2;
    private const ushort TypeUnsignedShort = 3;
    private const ushort TypeUnsignedLong = 4;
    private const ushort TypeUnsignedRational = 5;

    public bool TryRead(string imagePath, out ExifData exifData)
    {
        try
        {
            using var stream = File.OpenRead(imagePath);
            return TryRead(stream, out exifData);
        }
        catch (IOException)
        {
            exifData = new ExifData(null, null, null);
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            exifData = new ExifData(null, null, null);
            return false;
        }
    }

    public bool TryRead(Stream imageStream, out ExifData exifData)
    {
        exifData = new ExifData(null, null, null);
        if (!imageStream.CanRead)
        {
            return false;
        }

        Stream workingStream = imageStream;
        var disposeWorkingStream = false;
        if (!imageStream.CanSeek)
        {
            var buffer = new MemoryStream();
            imageStream.CopyTo(buffer);
            buffer.Position = 0;
            workingStream = buffer;
            disposeWorkingStream = true;
        }

        try
        {
            if (workingStream.Length < 8)
            {
                return false;
            }

            workingStream.Position = 0;
            using var reader = new BinaryReader(workingStream, Encoding.ASCII, leaveOpen: true);
            var header = reader.ReadBytes(4);
            workingStream.Position = 0;

            byte[]? tiffBytes = null;
            if (header[0] == 0xFF && header[1] == 0xD8)
            {
                tiffBytes = TryReadTiffFromJpeg(reader);
            }
            else if (LooksLikeTiff(header))
            {
                tiffBytes = reader.ReadBytes((int)workingStream.Length);
            }

            if (tiffBytes is null || tiffBytes.Length == 0)
            {
                return false;
            }

            return TryParseTiffExif(tiffBytes, out exifData);
        }
        catch (IOException)
        {
            exifData = new ExifData(null, null, null);
            return false;
        }
        catch (ObjectDisposedException)
        {
            exifData = new ExifData(null, null, null);
            return false;
        }
        catch (NotSupportedException)
        {
            exifData = new ExifData(null, null, null);
            return false;
        }
        finally
        {
            if (disposeWorkingStream)
            {
                workingStream.Dispose();
            }
        }
    }

    private static bool LooksLikeTiff(byte[] header)
    {
        return
            (header[0] == 0x49 && header[1] == 0x49 && header[2] == 0x2A && header[3] == 0x00) ||
            (header[0] == 0x4D && header[1] == 0x4D && header[2] == 0x00 && header[3] == 0x2A);
    }

    private static byte[]? TryReadTiffFromJpeg(BinaryReader reader)
    {
        var stream = reader.BaseStream;
        stream.Position = 2;

        while (stream.Position + 4 <= stream.Length)
        {
            if (reader.ReadByte() != 0xFF)
            {
                continue;
            }

            byte marker;
            do
            {
                marker = reader.ReadByte();
            } while (marker == 0xFF);

            if (marker is 0xD9 or 0xDA)
            {
                return null;
            }

            if (marker is >= 0xD0 and <= 0xD7 || marker == 0x01)
            {
                continue;
            }

            if (stream.Position + 2 > stream.Length)
            {
                return null;
            }

            var segmentLength = ReadUInt16BigEndian(reader);
            if (segmentLength < 2)
            {
                return null;
            }

            var payloadLength = segmentLength - 2;
            if (stream.Position + payloadLength > stream.Length)
            {
                return null;
            }

            if (marker != 0xE1 || payloadLength < 6)
            {
                stream.Position += payloadLength;
                continue;
            }

            var payload = reader.ReadBytes(payloadLength);
            if (payload[0] != 0x45 || payload[1] != 0x78 || payload[2] != 0x69 ||
                payload[3] != 0x66 || payload[4] != 0x00 || payload[5] != 0x00)
            {
                continue;
            }

            var tiffBytes = new byte[payload.Length - 6];
            Buffer.BlockCopy(payload, 6, tiffBytes, 0, tiffBytes.Length);
            return tiffBytes;
        }

        return null;
    }

    private static bool TryParseTiffExif(byte[] tiffBytes, out ExifData exifData)
    {
        exifData = new ExifData(null, null, null);

        if (tiffBytes.Length < 8)
        {
            return false;
        }

        var littleEndian = tiffBytes[0] == 0x49 && tiffBytes[1] == 0x49;
        var bigEndian = tiffBytes[0] == 0x4D && tiffBytes[1] == 0x4D;
        if (!littleEndian && !bigEndian)
        {
            return false;
        }

        var marker = ReadUInt16(tiffBytes, 2, littleEndian);
        if (marker != 42)
        {
            return false;
        }

        var ifd0Offset = ReadUInt32(tiffBytes, 4, littleEndian);
        if (!TryReadIfdEntries(tiffBytes, ifd0Offset, littleEndian, out var ifd0Entries))
        {
            return false;
        }

        DateTime? takenAt = ReadDateFromIfd(tiffBytes, ifd0Entries, littleEndian, [0x0132]);
        double? latitude = null;
        double? longitude = null;

        var exifIfdOffset = ReadOffsetFromIfd(ifd0Entries, 0x8769, tiffBytes, littleEndian);
        if (exifIfdOffset is not null && TryReadIfdEntries(tiffBytes, exifIfdOffset.Value, littleEndian, out var exifEntries))
        {
            takenAt ??= ReadDateFromIfd(tiffBytes, exifEntries, littleEndian, [0x9003, 0x9004]);
        }

        var gpsIfdOffset = ReadOffsetFromIfd(ifd0Entries, 0x8825, tiffBytes, littleEndian);
        if (gpsIfdOffset is not null &&
            TryReadIfdEntries(tiffBytes, gpsIfdOffset.Value, littleEndian, out var gpsEntries) &&
            TryReadGps(gpsEntries, tiffBytes, littleEndian, out var lat, out var lon))
        {
            latitude = lat;
            longitude = lon;
        }

        if (takenAt is null && latitude is null && longitude is null)
        {
            return false;
        }

        exifData = new ExifData(takenAt, latitude, longitude);
        return true;
    }

    private static DateTime? ReadDateFromIfd(byte[] bytes, IReadOnlyCollection<IfdEntry> entries, bool littleEndian, ushort[] candidateTags)
    {
        foreach (var tag in candidateTags)
        {
            var entry = entries.FirstOrDefault(item => item.Tag == tag);
            if (entry is null || entry.Type != TypeAscii)
            {
                continue;
            }

            var rawValue = GetEntryBytes(bytes, entry, littleEndian);
            if (rawValue is null)
            {
                continue;
            }

            var text = Encoding.ASCII.GetString(rawValue).TrimEnd('\0', ' ');
            if (DateTime.TryParseExact(
                    text,
                    "yyyy:MM:dd HH:mm:ss",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeLocal,
                    out var takenAt))
            {
                return takenAt;
            }
        }

        return null;
    }

    private static uint? ReadOffsetFromIfd(IReadOnlyCollection<IfdEntry> entries, ushort tag, byte[] bytes, bool littleEndian)
    {
        var entry = entries.FirstOrDefault(item => item.Tag == tag);
        if (entry is null || entry.Count == 0)
        {
            return null;
        }

        if (entry.Type is TypeUnsignedLong && entry.Count >= 1)
        {
            return entry.ValueOrOffset;
        }

        var raw = GetEntryBytes(bytes, entry, littleEndian);
        if (raw is null || raw.Length < 4)
        {
            return null;
        }

        return ReadUInt32(raw, 0, littleEndian);
    }

    private static bool TryReadGps(
        IReadOnlyCollection<IfdEntry> entries,
        byte[] bytes,
        bool littleEndian,
        out double latitude,
        out double longitude)
    {
        latitude = 0;
        longitude = 0;

        var latRef = ReadGpsRef(entries, bytes, littleEndian, 0x0001);
        var lonRef = ReadGpsRef(entries, bytes, littleEndian, 0x0003);
        var latValues = ReadGpsComponents(entries, bytes, littleEndian, 0x0002);
        var lonValues = ReadGpsComponents(entries, bytes, littleEndian, 0x0004);

        if (latRef is null || lonRef is null || latValues is null || lonValues is null)
        {
            return false;
        }

        latitude = latValues.Value.Degrees + latValues.Value.Minutes / 60d + latValues.Value.Seconds / 3600d;
        longitude = lonValues.Value.Degrees + lonValues.Value.Minutes / 60d + lonValues.Value.Seconds / 3600d;

        if (latRef.Equals("S", StringComparison.OrdinalIgnoreCase))
        {
            latitude *= -1;
        }

        if (lonRef.Equals("W", StringComparison.OrdinalIgnoreCase))
        {
            longitude *= -1;
        }

        return true;
    }

    private static string? ReadGpsRef(IReadOnlyCollection<IfdEntry> entries, byte[] bytes, bool littleEndian, ushort tag)
    {
        var entry = entries.FirstOrDefault(item => item.Tag == tag);
        if (entry is null || entry.Type != TypeAscii)
        {
            return null;
        }

        var raw = GetEntryBytes(bytes, entry, littleEndian);
        if (raw is null || raw.Length == 0)
        {
            return null;
        }

        return Encoding.ASCII.GetString(raw).TrimEnd('\0', ' ');
    }

    private static (double Degrees, double Minutes, double Seconds)? ReadGpsComponents(
        IReadOnlyCollection<IfdEntry> entries,
        byte[] bytes,
        bool littleEndian,
        ushort tag)
    {
        var entry = entries.FirstOrDefault(item => item.Tag == tag);
        if (entry is null || entry.Type != TypeUnsignedRational || entry.Count < 3)
        {
            return null;
        }

        var totalByteCount = (long)entry.Count * 8;
        if (entry.ValueOrOffset > int.MaxValue || totalByteCount > int.MaxValue)
        {
            return null;
        }

        if ((long)entry.ValueOrOffset + totalByteCount > bytes.Length)
        {
            return null;
        }

        var offset = (int)entry.ValueOrOffset;
        var degrees = ReadRational(bytes, offset, littleEndian);
        var minutes = ReadRational(bytes, offset + 8, littleEndian);
        var seconds = ReadRational(bytes, offset + 16, littleEndian);

        if (degrees is null || minutes is null || seconds is null)
        {
            return null;
        }

        return (degrees.Value, minutes.Value, seconds.Value);
    }

    private static double? ReadRational(byte[] bytes, int offset, bool littleEndian)
    {
        if (offset + 8 > bytes.Length)
        {
            return null;
        }

        var numerator = ReadUInt32(bytes, offset, littleEndian);
        var denominator = ReadUInt32(bytes, offset + 4, littleEndian);
        if (denominator == 0)
        {
            return null;
        }

        return numerator / (double)denominator;
    }

    private static byte[]? GetEntryBytes(byte[] bytes, IfdEntry entry, bool littleEndian)
    {
        var typeSize = GetTypeSize(entry.Type);
        if (typeSize <= 0 || entry.Count <= 0)
        {
            return null;
        }

        var byteLengthLong = (long)typeSize * entry.Count;
        if (byteLengthLong <= 0 || byteLengthLong > int.MaxValue)
        {
            return null;
        }

        var byteLength = (int)byteLengthLong;
        if (byteLength <= 4)
        {
            var inlineBytes = new byte[4];
            WriteUInt32(inlineBytes, 0, entry.ValueOrOffset, littleEndian);
            return inlineBytes.Take(byteLength).ToArray();
        }

        if (entry.ValueOrOffset > int.MaxValue || (long)entry.ValueOrOffset + byteLength > bytes.Length)
        {
            return null;
        }

        var result = new byte[byteLength];
        Buffer.BlockCopy(bytes, (int)entry.ValueOrOffset, result, 0, byteLength);
        return result;
    }

    private static int GetTypeSize(ushort type) => type switch
    {
        1 => 1, // BYTE
        TypeAscii => 1,
        TypeUnsignedShort => 2,
        TypeUnsignedLong => 4,
        TypeUnsignedRational => 8,
        7 => 1, // UNDEFINED
        9 => 4, // SLONG
        10 => 8, // SRATIONAL
        _ => 0
    };

    private static bool TryReadIfdEntries(byte[] bytes, uint ifdOffset, bool littleEndian, out List<IfdEntry> entries)
    {
        entries = [];
        if (ifdOffset > int.MaxValue || (long)ifdOffset + 2 > bytes.Length)
        {
            return false;
        }

        var offset = (int)ifdOffset;
        var count = ReadUInt16(bytes, offset, littleEndian);
        var entryStart = offset + 2;

        for (var i = 0; i < count; i++)
        {
            var entryOffset = entryStart + i * 12;
            if (entryOffset + 12 > bytes.Length)
            {
                return false;
            }

            var tag = ReadUInt16(bytes, entryOffset, littleEndian);
            var type = ReadUInt16(bytes, entryOffset + 2, littleEndian);
            var valueCount = ReadUInt32(bytes, entryOffset + 4, littleEndian);
            var valueOrOffset = ReadUInt32(bytes, entryOffset + 8, littleEndian);
            entries.Add(new IfdEntry(tag, type, valueCount, valueOrOffset));
        }

        return true;
    }

    private static ushort ReadUInt16BigEndian(BinaryReader reader)
    {
        var b0 = reader.ReadByte();
        var b1 = reader.ReadByte();
        return (ushort)((b0 << 8) | b1);
    }

    private static ushort ReadUInt16(byte[] bytes, int offset, bool littleEndian)
    {
        return littleEndian
            ? (ushort)(bytes[offset] | (bytes[offset + 1] << 8))
            : (ushort)((bytes[offset] << 8) | bytes[offset + 1]);
    }

    private static uint ReadUInt32(byte[] bytes, int offset, bool littleEndian)
    {
        if (littleEndian)
        {
            return (uint)(
                bytes[offset] |
                (bytes[offset + 1] << 8) |
                (bytes[offset + 2] << 16) |
                (bytes[offset + 3] << 24));
        }

        return (uint)(
            (bytes[offset] << 24) |
            (bytes[offset + 1] << 16) |
            (bytes[offset + 2] << 8) |
            bytes[offset + 3]);
    }

    private static void WriteUInt32(byte[] bytes, int offset, uint value, bool littleEndian)
    {
        if (littleEndian)
        {
            bytes[offset] = (byte)(value & 0xFF);
            bytes[offset + 1] = (byte)((value >> 8) & 0xFF);
            bytes[offset + 2] = (byte)((value >> 16) & 0xFF);
            bytes[offset + 3] = (byte)((value >> 24) & 0xFF);
            return;
        }

        bytes[offset] = (byte)((value >> 24) & 0xFF);
        bytes[offset + 1] = (byte)((value >> 16) & 0xFF);
        bytes[offset + 2] = (byte)((value >> 8) & 0xFF);
        bytes[offset + 3] = (byte)(value & 0xFF);
    }

    private sealed record IfdEntry(ushort Tag, ushort Type, uint Count, uint ValueOrOffset);
}
