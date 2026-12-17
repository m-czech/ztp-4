using System.Buffers.Binary;
using System.IO.Compression;
using Weather.Domain;
using Weather.Rendering;

namespace Weather.Tests;

public class RenderingTests
{
    [Fact]
    public void Color_scale_interpolates_and_makes_missing_transparent()
    {
        var scale = new ColorScale([new(0, "#000000"), new(10, "#ff0000"), new(20, "#ffffff80")]);
        Assert.Equal(new Rgba(128, 0, 0, 255), scale.Map(5));
        Assert.Equal(new Rgba(0, 0, 0, 255), scale.Map(-100));
        Assert.Equal(new Rgba(255, 255, 255, 128), scale.Map(100));
        Assert.Equal(Rgba.Transparent, scale.Map(float.NaN));
    }

    [Fact]
    public void Probability_and_spread_use_dedicated_scales()
    {
        var catalog = new ColorScaleCatalog();
        Assert.Equal(100, catalog.For(VariableIds.Temperature2m, ValueKind.Probability).Stops[^1].Value);
        Assert.Equal(5, catalog.For(VariableIds.Temperature2m, ValueKind.Dispersion).Stops[^1].Value);
        Assert.Equal(-40, catalog.For(VariableIds.Temperature2m, ValueKind.Physical).Stops[0].Value);
    }

    [Fact]
    public void Png_has_valid_structure_and_pixels()
    {
        byte[] rgba = [255, 0, 0, 255, 0, 255, 0, 128, 0, 0, 255, 255, 1, 2, 3, 4];
        byte[] png = PngEncoder.Encode(rgba, 2, 2);

        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
        Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)));
        Assert.Equal("IEND", System.Text.Encoding.ASCII.GetString(png, png.Length - 8, 4));
        Assert.Equal(0xAE426082u, BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(png.Length - 4))); // CRC("IEND")

        Assert.Equal(rgba, DecodeIdat(png, 2, 2));
    }

    [Fact]
    public void Renderer_draws_field_in_mercator()
    {
        var grid = new LatLonGrid(360, 181, 90, 0, -1, 1);
        var values = Enumerable.Range(0, grid.Size).Select(k => k / 360 < 90 ? 20f : -20f).ToArray(); // N ciepło, S zimno
        var field = new GridField(grid, values, "°C");
        var scale = new ColorScale([new(-20, "#0000ff"), new(20, "#ff0000")]);

        var png = new FieldRenderer().RenderPng(field, scale, MercatorProjection.WebMercator,
            ProjectedExtent.FromTile(0, 0, 0), new RenderOptions(4, 4));
        var pixels = DecodeIdat(png, 4, 4);

        Assert.Equal(new Rgba(255, 0, 0, 255), Pixel(pixels, 4, 1, 0));
        Assert.Equal(new Rgba(0, 0, 255, 255), Pixel(pixels, 4, 1, 3));
    }

    private static Rgba Pixel(byte[] rgba, int width, int x, int y)
    {
        int o = (y * width + x) * 4;
        return new Rgba(rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]);
    }

    /// <summary>Odwraca kompresję i filtr "Sub" – sprawdza, że dane PNG dekodują się do wejścia.</summary>
    private static byte[] DecodeIdat(byte[] png, int width, int height)
    {
        int position = 8;
        while (System.Text.Encoding.ASCII.GetString(png, position + 4, 4) != "IDAT")
        {
            position += 12 + BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(position));
        }

        int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(position));
        using var zlib = new ZLibStream(new MemoryStream(png, position + 8, length), CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        var data = raw.ToArray();

        int stride = width * 4;
        var result = new byte[stride * height];
        for (int y = 0; y < height; y++)
        {
            Assert.Equal(1, data[y * (stride + 1)]);
            for (int x = 0; x < stride; x++)
            {
                byte left = x >= 4 ? result[y * stride + x - 4] : (byte)0;
                result[y * stride + x] = (byte)(data[y * (stride + 1) + 1 + x] + left);
            }
        }

        return result;
    }
}
