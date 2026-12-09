using SkiaSharp;

namespace G3AspNet.Services;

/// <summary>
/// Genera miniaturas WebP pequeñas a partir de una imagen subida (JPG, PNG, GIF o WebP).
/// Respeta la orientación EXIF de las fotos de móvil y conserva la transparencia.
/// </summary>
public static class ImageThumbnailer
{
    /// <summary>Lado mayor de la miniatura en píxeles: cubre las miniaturas de 2–7,5 rem en pantallas de alta densidad.</summary>
    public const int MaxSize = 320;

    private const int WebpQuality = 80;

    /// <summary>Devuelve la miniatura en WebP, o <c>null</c> si la imagen no se puede decodificar.</summary>
    public static byte[]? Create(byte[] source, int maxSize = MaxSize)
    {
        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            return null;
        }

        var info = codec.Info.WithAlphaType(
            codec.Info.AlphaType == SKAlphaType.Opaque ? SKAlphaType.Opaque : SKAlphaType.Premul);
        using var decoded = SKBitmap.Decode(codec, info);
        if (decoded is null)
        {
            return null;
        }

        using var oriented = ApplyOrigin(decoded, codec.EncodedOrigin);
        var scale = Math.Min(1f, (float)maxSize / Math.Max(oriented.Width, oriented.Height));
        var size = new SKSizeI(
            Math.Max(1, (int)Math.Round(oriented.Width * scale)),
            Math.Max(1, (int)Math.Round(oriented.Height * scale)));

        using var resized = oriented.Resize(size, new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (resized is null)
        {
            return null;
        }

        using var image = SKImage.FromBitmap(resized);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, WebpQuality);
        return encoded?.ToArray();
    }

    /// <summary>Gira o refleja el mapa de bits según la orientación EXIF para que la miniatura salga derecha.</summary>
    private static SKBitmap ApplyOrigin(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
        {
            return bitmap.Copy();
        }

        var swapsAxes = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var width = swapsAxes ? bitmap.Height : bitmap.Width;
        var height = swapsAxes ? bitmap.Width : bitmap.Height;

        var result = new SKBitmap(bitmap.Info.WithSize(width, height));
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight: // espejo horizontal
                canvas.Scale(-1, 1, width / 2f, 0);
                break;
            case SKEncodedOrigin.BottomRight: // 180°
                canvas.RotateDegrees(180, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.BottomLeft: // espejo vertical
                canvas.Scale(1, -1, 0, height / 2f);
                break;
            case SKEncodedOrigin.LeftTop: // traspuesta
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop: // 90° horario
                canvas.Translate(width, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom: // transversa
                canvas.Translate(width, height);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.LeftBottom: // 90° antihorario
                canvas.Translate(0, height);
                canvas.RotateDegrees(-90);
                break;
        }

        canvas.DrawBitmap(bitmap, 0, 0);
        return result;
    }
}
