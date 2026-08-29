using SkiaSharp;
using ZXing;
using ZXing.SkiaSharp;

namespace SportFacilityHub.Services
{
    /// <summary>
    /// Renders a barcode image for a user's barcode number - direct port of
    /// barcode_gen.py's BarcodeGenerator class.
    ///
    /// Uses ZXing.Net (a pure-managed Code128 encoder - no native/system
    /// library needed, unlike python-barcode which at least ships pure
    /// Python too) for the "real, scannable barcode" path. If that
    /// somehow fails, falls back to a deterministic pseudo-barcode that
    /// still *looks* right (same digits, same layout) but isn't a real
    /// scannable encoding - matching the python module's fallback
    /// behaviour when python-barcode isn't installed.
    ///
    /// Just like the python version, the real render draws bars only (no
    /// text underneath - python explicitly sets write_text=False); only
    /// the pseudo-barcode fallback prints the digits as text.
    /// </summary>
    public interface IBarcodeGenerator
    {
        byte[] GetBarcodeImage(string number);

        /// <summary>
        /// Generates a QR code encoding arbitrary text (a URL, for the
        /// payment flow) - same ZXing.Net encoder as the Code128 barcode,
        /// just a different symbology.
        /// </summary>
        byte[] GetQrImage(string content, int size = 320);
    }

    public class BarcodeGenerator : IBarcodeGenerator
    {
        private const int Width = 360;
        private const int Height = 110;

        public byte[] GetQrImage(string content, int size = 320)
        {
            if (string.IsNullOrWhiteSpace(content)) return null;

            var writer = new BarcodeWriter
            {
                Format = BarcodeFormat.QR_CODE,
                Options = new ZXing.Common.EncodingOptions
                {
                    Width = size,
                    Height = size,
                    Margin = 1
                }
            };
            using var bitmap = writer.Write(content);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }

        public byte[] GetBarcodeImage(string number)
        {
            var digits = DigitsOnly(number);
            if (string.IsNullOrEmpty(digits))
                return null;

            try
            {
                return RenderRealBarcode(digits);
            }
            catch
            {
                return RenderPseudoBarcode(digits); // fall through, same as the python module
            }
        }

        private static string DigitsOnly(string value) =>
            new string((value ?? "").Where(char.IsDigit).ToArray());

        // ---- real Code128 barcode, bars only (no text), matching write_text=False ----
        private byte[] RenderRealBarcode(string digits)
        {
            var writer = new BarcodeWriter
            {
                Format = BarcodeFormat.CODE_128,
                Options = new ZXing.Common.EncodingOptions
                {
                    Width = Width,
                    Height = 70,
                    Margin = 10,
                    PureBarcode = true // no text drawn underneath
                }
            };
            using var bitmap = writer.Write(digits);

            // Composite onto a white canvas the same overall size as the
            // pseudo-barcode output, so both code paths look consistent
            // wherever they're displayed.
            using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.White);
            var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
            canvas.DrawBitmap(bitmap, new SKRect(0, 10, Width, 80), sampling);

            using var image = surface.Snapshot();
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }

        // ---- deterministic bar pattern, digits printed underneath -------------
        // Direct port of _render_pseudo_barcode: same seeded PRNG walk, same
        // proportions, only used as a visual stand-in if the real encoder fails.
        private byte[] RenderPseudoBarcode(string digits)
        {
            using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.White);

            using var barPaint = new SKPaint { Color = SKColors.Black, IsAntialias = false };

            uint seed = Md5Seed(digits);
            float x = 14;
            const float barTop = 10, barBottom = Height - 32;
            while (x < Width - 14)
            {
                seed = seed * 1103515245u + 12345u;
                var barW = 2 + (seed % 3);
                seed = seed * 1103515245u + 12345u;
                if (seed % 5 != 0)
                    canvas.DrawRect(new SKRect(x, barTop, x + barW, barBottom), barPaint);
                x += barW + 1;
            }

            using var font = new SKFont(SKTypeface.FromFamilyName("Consolas", SKFontStyle.Normal), 20);
            using var textPaint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
            var textWidth = font.MeasureText(digits);
            canvas.DrawText(digits, (Width - textWidth) / 2, barBottom + 24, SKTextAlign.Left, font, textPaint);

            using var image = surface.Snapshot();
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }

        private static uint Md5Seed(string digits)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var hash = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(digits));
            // Same idea as python's int(hexdigest, 16) truncated by later &
            // 0xFFFFFFFF operations - just need a deterministic 32-bit seed.
            return BitConverter.ToUInt32(hash, 0);
        }
    }
}
