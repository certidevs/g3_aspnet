using G3AspNet.Services;
using SkiaSharp;

namespace G3AspNet.Tests;

/// <summary>Generación de miniaturas WebP pequeñas.</summary>
public sealed class ImageThumbnailerTests
{
    [Theory]
    [InlineData(1600, 900, 320, 180)]
    [InlineData(900, 1600, 180, 320)]
    [InlineData(200, 100, 200, 100)]
    public void Create_KeepsAspectRatio_AndNeverEnlarges(int width, int height, int expectedWidth, int expectedHeight)
    {
        var thumbnail = ImageThumbnailer.Create(TestImages.Jpg(width, height));

        Assert.NotNull(thumbnail);
        Assert.Equal(SKEncodedImageFormat.Webp, TestImages.Format(thumbnail!));
        Assert.Equal((expectedWidth, expectedHeight), TestImages.Size(thumbnail!));
    }

    [Fact]
    public void Create_IsMuchSmallerThanTheOriginal()
    {
        var original = TestImages.Png(2000, 1500);

        var thumbnail = ImageThumbnailer.Create(original);

        Assert.True(thumbnail!.Length * 5 < original.Length);
    }

    [Fact]
    public void Create_PreservesTransparency()
    {
        var thumbnail = ImageThumbnailer.Create(TestImages.Png(640, 640, transparent: true));

        Assert.Equal(0, TestImages.PixelAt(thumbnail!, 300, 300).Alpha);
        Assert.Equal(255, TestImages.PixelAt(thumbnail!, 20, 20).Alpha);
    }

    [Fact]
    public void Create_ReturnsNull_ForContentThatIsNotADecodableImage()
    {
        Assert.Null(ImageThumbnailer.Create([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0]));
        Assert.Null(ImageThumbnailer.Create([]));
    }
}
