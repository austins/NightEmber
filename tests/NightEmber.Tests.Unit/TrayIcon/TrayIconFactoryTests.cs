using Avalonia;
using Avalonia.Media.Imaging;
using NightEmber.TrayIcon;
using System.Runtime.InteropServices;
using TUnit.Assertions.Enums;

namespace NightEmber.Tests.Unit.TrayIcon;

internal sealed class TrayIconFactoryTests
{
    private const int BytesPerPixel = 4;

    [Test]
    [Arguments(true, 255, 168, 60)]
    [Arguments(false, 150, 160, 175)]
    public async Task Render_State_ReturnsTransparentMoonWithExpectedColor(bool isOn, int red, int green, int blue)
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Act
            using var bitmap = TrayIconFactory.Render(isOn);
            var pixels = ReadPixels(bitmap);

            // Assert
            await Assert.That(bitmap.PixelSize).IsEqualTo(new PixelSize(32, 32));
            await Assert.That(PixelAt(pixels, bitmap.PixelSize.Width, 7, 16))
                .IsEquivalentTo([(byte)blue, (byte)green, (byte)red, byte.MaxValue], CollectionOrdering.Matching);
            await Assert.That(PixelAt(pixels, bitmap.PixelSize.Width, 0, 0)[3]).IsEqualTo(0);
            await Assert.That(PixelAt(pixels, bitmap.PixelSize.Width, 25, 12)[3]).IsEqualTo(0);
        });
    }

    [Test]
    public async Task Create_State_ReturnsIndependentIcons()
    {
        await AvaloniaTestHelper.RunAsync(async () =>
        {
            // Act
            var on = TrayIconFactory.Create(true);
            var off = TrayIconFactory.Create(false);

            // Assert
            await Assert.That(on).IsNotNull();
            await Assert.That(off).IsNotSameReferenceAs(on);
        });
    }

    private static byte[] ReadPixels(RenderTargetBitmap bitmap)
    {
        var stride = bitmap.PixelSize.Width * BytesPerPixel;
        var pixels = new byte[stride * bitmap.PixelSize.Height];
        var buffer = Marshal.AllocHGlobal(pixels.Length);
        try
        {
            bitmap.CopyPixels(new PixelRect(bitmap.PixelSize), buffer, pixels.Length, stride);
            Marshal.Copy(buffer, pixels, 0, pixels.Length);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return pixels;
    }

    // Bgra8888 order: blue, green, red, alpha.
    private static byte[] PixelAt(byte[] pixels, int width, int x, int y)
    {
        return pixels[((y * width + x) * BytesPerPixel)..][..BytesPerPixel];
    }
}
