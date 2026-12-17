using Weather.Domain;

namespace Weather.Rendering;

public sealed record RenderOptions(int Width, int Height, double GraticuleDegrees = 0);

/// <summary>
/// Rysuje pole na obrazie w zadanym odwzorowaniu: dla każdego piksela liczy (λ, φ) odwzorowaniem
/// odwrotnym, próbkuje pole (interpolacja dwuliniowa) i nadaje kolor ze skali.
/// </summary>
public sealed class FieldRenderer
{
    public const int MaxSize = 4096;
    private static readonly Rgba GraticuleColor = new(40, 40, 40, 160);

    public byte[] RenderPng(GridField field, ColorScale scale, IMapProjection projection, ProjectedExtent extent,
        RenderOptions options)
    {
        int width = options.Width, height = options.Height;
        if (width is < 1 or > MaxSize || height is < 1 or > MaxSize)
        {
            throw new ArgumentException($"Rozmiar obrazu musi mieścić się w 1..{MaxSize} px.");
        }

        var rgba = new byte[width * height * 4];
        double pixelWidth = extent.Width / width, pixelHeight = extent.Height / height;

        Parallel.For(0, height, row =>
        {
            double y = extent.MaxY - (row + 0.5) * pixelHeight;
            for (int col = 0; col < width; col++)
            {
                double x = extent.MinX + (col + 0.5) * pixelWidth;
                var (lon, lat) = projection.Inverse(x, y);
                var color = options.GraticuleDegrees > 0 &&
                            CrossesGraticule(projection, x, y, pixelWidth, pixelHeight, options.GraticuleDegrees)
                    ? GraticuleColor
                    : scale.Map(field.Sample(lat, lon));

                int offset = (row * width + col) * 4;
                rgba[offset] = color.R;
                rgba[offset + 1] = color.G;
                rgba[offset + 2] = color.B;
                rgba[offset + 3] = color.A;
            }
        });

        return PngEncoder.Encode(rgba, width, height);
    }

    /// <summary>Czy między tym pikselem a sąsiadem z prawej/dołu przebiega południk lub równoleżnik siatki.</summary>
    private static bool CrossesGraticule(IMapProjection projection, double x, double y, double dx, double dy,
        double spacing)
    {
        var (lon, lat) = projection.Inverse(x, y);
        var (lonRight, _) = projection.Inverse(x + dx, y);
        var (_, latBelow) = projection.Inverse(x, y - dy);
        return Math.Floor(lon / spacing) != Math.Floor(lonRight / spacing) ||
               Math.Floor(lat / spacing) != Math.Floor(latBelow / spacing);
    }
}
