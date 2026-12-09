using SkiaSharp;

namespace G3AspNet.Tests;

/// <summary>Imágenes reales (decodificables) generadas al vuelo para las pruebas de miniaturas.</summary>
internal static class TestImages
{
    public static byte[] Png(int width, int height, bool transparent = false) =>
        Encode(width, height, SKEncodedImageFormat.Png, transparent);

    public static byte[] Jpg(int width, int height) => Encode(width, height, SKEncodedImageFormat.Jpeg, false);

    public static (int Width, int Height) Size(byte[] encoded)
    {
        using var codec = SKCodec.Create(new MemoryStream(encoded));
        return (codec.Info.Width, codec.Info.Height);
    }

    public static SKEncodedImageFormat Format(byte[] encoded)
    {
        using var codec = SKCodec.Create(new MemoryStream(encoded));
        return codec.EncodedFormat;
    }

    public static SKColor PixelAt(byte[] encoded, int x, int y)
    {
        using var bitmap = SKBitmap.Decode(encoded);
        return bitmap.GetPixel(x, y);
    }

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format, bool transparent)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(transparent ? SKColors.Transparent : SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(0, 0, width / 2f, height / 2f, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }
}
