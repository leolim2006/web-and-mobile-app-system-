using System.Text.RegularExpressions;
using SkiaSharp;
using Tesseract;
using ZXing;
using ZXing.SkiaSharp;

namespace SportFacilityHub.Services
{
    public class CardScanResult
    {
        public string Name { get; set; } = "";
        public string StudentId { get; set; } = "";
        public string ExpiryDate { get; set; } = "";
        public string BarcodeNumber { get; set; } = "";
        public List<string> Notes { get; set; } = new();
    }

    public interface ICardScanService
    {
        CardScanResult Scan(byte[] imageBytes);
    }

    /// <summary>
    /// Webcam-based student ID card scanner - direct port of id_scanner.py's
    /// module-level functions and CameraScanDialog._run_recognition. The
    /// browser does the live-preview + capture (see site.js
    /// initIdCardScanner + Users/Create.cshtml); this service does the same
    /// two independent recognition passes the desktop app did:
    ///
    ///   1. Barcode decode (ZXing.Net) -> barcode number. Direct equivalent
    ///      of the pyzbar pass - most reliable since it's reading encoded
    ///      bars, not guessing at printed text.
    ///   2. OCR (Tesseract) -> raw text -> regex/heuristic parse into
    ///      Name / Student ID / Expiry Date. Direct equivalent of the
    ///      pytesseract pass, using the exact same patterns and ignore-word
    ///      list as extract_text_fields().
    ///
    /// Like the python version, a missing/failed dependency for one pass
    /// (e.g. no eng.traineddata for OCR) doesn't block the other - each is
    /// wrapped independently and reported via Notes.
    /// </summary>
    public class CardScanService : ICardScanService
    {
        private static readonly Regex StudentIdPattern = new(@"\b(\d{2}[A-Z]{3}\d{5})\b", RegexOptions.Compiled);
        private static readonly Regex ExpiryPattern = new(@"\b(\d{2}[-/]\d{2}[-/]\d{4})\b", RegexOptions.Compiled);

        private static readonly string[] IgnoreNameWords =
        {
            "STUDENT", "TARUMT", "TUNKU", "ABDUL", "RAHMAN", "UNIVERSITY",
            "MANAGEMENT", "TECHNOLOGY", "EXPIRY", "DATE", "CARD"
        };

        // Points at wwwroot/tessdata by default - see README for how to get
        // eng.traineddata there (same idea as the python app needing the
        // separate Tesseract engine installed on the machine).
        private readonly string _tessDataPath;

        public CardScanService(IWebHostEnvironment env)
        {
            _tessDataPath = Path.Combine(env.WebRootPath, "tessdata");
        }

        public CardScanResult Scan(byte[] imageBytes)
        {
            var result = new CardScanResult();

            // ---- pass 1: barcode decode -------------------------------------
            try
            {
                result.BarcodeNumber = ExtractBarcodeNumber(imageBytes);
            }
            catch (Exception ex)
            {
                result.Notes.Add($"barcode reading failed ({ex.Message})");
            }

            // ---- pass 2: OCR text fields -------------------------------------
            if (!Directory.Exists(_tessDataPath) || !File.Exists(Path.Combine(_tessDataPath, "eng.traineddata")))
            {
                result.Notes.Add("text OCR needs eng.traineddata in wwwroot/tessdata - see README");
            }
            else
            {
                try
                {
                    var rawText = RunOcr(imageBytes);
                    foreach (var (key, value) in ExtractTextFields(rawText))
                    {
                        if (string.IsNullOrEmpty(value)) continue;
                        if (key == "name") result.Name = value;
                        else if (key == "student_id") result.StudentId = value;
                        else if (key == "expiry_date") result.ExpiryDate = value;
                    }
                }
                catch (Exception ex)
                {
                    result.Notes.Add($"OCR text reading failed ({ex.Message})");
                }
            }

            return result;
        }

        // ---- direct port of extract_barcode_number() --------------------------
        public static string ExtractBarcodeNumber(byte[] imageBytes)
        {
            using var bitmap = SKBitmap.Decode(imageBytes);
            if (bitmap == null) return "";
            var reader = new BarcodeReader { AutoRotate = true, Options = { TryHarder = true } };
            var barcodeResult = reader.Decode(bitmap);
            var text = barcodeResult?.Text ?? "";
            return (text.Length > 0 && text.All(char.IsDigit)) ? text : "";
        }

        // ---- direct port of extract_text_fields() ------------------------------
        public static Dictionary<string, string> ExtractTextFields(string rawText)
        {
            var result = new Dictionary<string, string> { ["name"] = "", ["student_id"] = "", ["expiry_date"] = "" };
            var upperNoSpace = rawText.ToUpperInvariant().Replace(" ", "");

            var sidMatch = StudentIdPattern.Match(upperNoSpace);
            if (sidMatch.Success)
                result["student_id"] = sidMatch.Groups[1].Value;

            var expMatch = ExpiryPattern.Match(rawText);
            if (expMatch.Success)
                result["expiry_date"] = expMatch.Groups[1].Value.Replace("/", "-");

            // Name heuristic: the first all-letters line of 2+ words that isn't
            // one of the card's fixed labels and doesn't itself contain the
            // student ID - identical logic to the python version.
            foreach (var rawLine in rawText.Split('\n'))
            {
                var clean = rawLine.Trim();
                if (clean.Length == 0 || clean.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < 2)
                    continue;
                var lettersOnly = Regex.Replace(clean, "[^A-Za-z ]", "").Trim();
                if (lettersOnly.Length < 4) continue;
                if (IgnoreNameWords.Any(w => clean.ToUpperInvariant().Contains(w))) continue;
                if (StudentIdPattern.IsMatch(clean.Replace(" ", "").ToUpperInvariant())) continue;
                result["name"] = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(lettersOnly.ToLowerInvariant());
                break;
            }

            return result;
        }

        // ---- OCR preprocessing + recognition, mirroring the cv2 pipeline --------
        private string RunOcr(byte[] imageBytes)
        {
            using var original = SKBitmap.Decode(imageBytes);
            using var preprocessed = Preprocess(original);
            using var engine = new TesseractEngine(_tessDataPath, "eng", EngineMode.Default);
            using var pix = PixFromBitmap(preprocessed);
            using var page = engine.Process(pix);
            return page.GetText();
        }

        // Grayscale + 1.6x upscale, matching cv2.cvtColor(GRAY) + cv2.resize
        // (adaptive thresholding is left to Tesseract's own binarization,
        // which is why this stays simpler than the python cv2 pipeline).
        private static SKBitmap Preprocess(SKBitmap source)
        {
            var scale = 1.6f;
            var target = new SKBitmap((int)(source.Width * scale), (int)(source.Height * scale), SKColorType.Gray8, SKAlphaType.Opaque);
            using var canvas = new SKCanvas(target);
            var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
            canvas.DrawBitmap(source, new SKRect(0, 0, target.Width, target.Height), sampling);
            return target;
        }

        private static Pix PixFromBitmap(SKBitmap bitmap)
        {
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return Pix.LoadFromMemory(data.ToArray());
        }
    }
}
