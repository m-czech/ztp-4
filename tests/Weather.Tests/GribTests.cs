using System.Buffers.Binary;
using Weather.Data.Grib;
using Weather.Eccodes;

namespace Weather.Tests;

public class GribTests
{
    [Fact]
    public void Locate_finds_grib2_messages_and_skips_garbage()
    {
        byte[] first = FakeGrib2(40), second = FakeGrib2(24);
        byte[] data = [.. "xx"u8, .. first, .. "GRIBjunk"u8, .. second, .. "tail"u8];

        var messages = GribReader.Locate(data);

        Assert.Equal([(2, 40), (2 + 40 + 8, 24)], messages);
    }

    [Fact]
    public void Locate_rejects_truncated_message()
    {
        var message = FakeGrib2(40);
        Assert.Empty(GribReader.Locate(message.AsSpan(0, 30)));
    }

    /// <summary>
    /// Test integracyjny z prawdziwym ecCodes: dekoduje próbkę GRIB2 dostarczaną z biblioteką.
    /// W kontenerze (etap "build" Dockerfile) ecCodes jest zawsze dostępny.
    /// </summary>
    [Fact]
    public void Eccodes_decodes_bundled_sample()
    {
        Assert.SkipUnless(EccodesLibrary.TryGetVersion(out var version, out _), "Brak biblioteki ecCodes");
        string? sample = SamplePath("regular_ll_sfc_grib2.tmpl");
        Assert.SkipWhen(sample is null, "Brak próbek ecCodes");

        var fields = new EccodesGribDecoder().Decode(File.ReadAllBytes(sample!));

        var field = Assert.Single(fields);
        Assert.StartsWith("2.", version);
        Assert.Equal(field.Grid.Size, field.Values.Length);
        Assert.True(field.Grid.Ni > 1 && field.Grid.Nj > 1);
        Assert.False(string.IsNullOrEmpty(field.Info.ShortName));

        using var message = GribReader.ReadAll(File.ReadAllBytes(sample!)).Single();
        Assert.Equal(field.Grid.Ni, message.GetLong("Ni"));
        Assert.Equal(2, message.GetLong("edition"));
        Assert.Equal("regular_ll", message.GetString("gridType"));
    }

    private static string? SamplePath(string name)
    {
        string[] directories =
        [
            Environment.GetEnvironmentVariable("ECCODES_SAMPLES_PATH") ?? "",
            "/opt/eccodes/share/eccodes/samples",
            "/usr/share/eccodes/samples",
            @"C:\eccodes\share\eccodes\samples",
        ];
        return directories.Select(d => Path.Combine(d, name)).FirstOrDefault(File.Exists);
    }

    private static byte[] FakeGrib2(int length)
    {
        var message = new byte[length];
        "GRIB"u8.CopyTo(message);
        message[7] = 2;
        BinaryPrimitives.WriteUInt64BigEndian(message.AsSpan(8), (ulong)length);
        "7777"u8.CopyTo(message.AsSpan(length - 4));
        return message;
    }
}
