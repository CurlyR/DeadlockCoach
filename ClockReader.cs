using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace LaneCoach
{
    // Only receives the caller's clock rectangle. No windows, files or network access.
    // Calls are serialized by the dashboard's single background reader.
    internal sealed class ClockReader
    {
        private OcrEngine engine;
        private readonly byte[] pixels = new byte[320 * 168 * 4];
        private static readonly double[] Thresholds = { .65, .70, .50 };
        private static readonly Regex TimePattern = new Regex(
            @"^([0-9OIil]{1,2})([:.;·•∙꞉∶。]?)([0-9OIil]{2})$", RegexOptions.CultureInvariant);

        private static int ParseDigits(string value)
        {
            return int.Parse(value.Replace('O','0').Replace('I','1').Replace('l','1').Replace('i','1'));
        }

        private static int ParseTime(string text, bool hasColon)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 20) return -1;
            text = Regex.Replace(text.Normalize(NormalizationForm.FormKC), @"\s", "");
            Match m = TimePattern.Match(text);
            if (!m.Success || (m.Groups[2].Length == 0 && !hasColon)) return -1;
            int digits = 0;
            foreach (char c in text) if (c >= '0' && c <= '9') ++digits;
            if (digits < 2) return -1;
            int minutes = ParseDigits(m.Groups[1].Value);
            int seconds = ParseDigits(m.Groups[3].Value);
            return seconds >= 60 ? -1 : 60 * minutes + seconds;
        }

        // The Korean Windows recognizer sometimes loses ':' between digits. An isolated
        // pair of small vertical dots near the center distinguishes a timer from a score.
        private static bool ColonShape(byte[] image, int width, int height)
        {
            int[] top = new int[width], bottom = new int[width], count = new int[width];
            int first = height, last = -1, left = width, right = -1;
            for (int x = 0; x < width; ++x)
            {
                for (int y = 0; y < height; ++y)
                {
                    if (image[y * width + x] != 0) continue;
                    if (count[x]++ == 0) top[x] = y;
                    bottom[x] = y;
                    first = Math.Min(first, y);
                    last = Math.Max(last, y);
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }
            }
            int h = last - first + 1;
            if (h < 9 || right - left < 2 * h) return false;
            for (int x = left; x <= right; ++x)
            {
                if (count[x] == 0) continue;
                int start = x;
                while (x < right && count[x + 1] > 0) x++;
                if (x - start + 1 > h * .38 || start - left < .19 * (right - left) || x - left > .64 * (right - left)) continue;
                int mid = (x + start) / 2;
                int span = bottom[mid] - top[mid] + 1;
                if (span < h * .33 || span > h * .98 || count[mid] > .80 * span) continue;
                int runs = 0;
                bool dot = false;
                for (int y = top[mid]; y <= bottom[mid]; ++y)
                {
                    bool ink = image[y * width + mid] == 0;
                    if (ink && !dot) ++runs;
                    dot = ink;
                }
                if (runs == 2) return true;
            }
            return false;
        }

        private int Recognize(byte[] mono, int width, int height, bool colon)
        {
            if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null) return -1;
            // Using a WinRT DataWriter avoids a dependency on the Windows SDK.
            using (var writer = new DataWriter())
            {
                writer.WriteBytes(mono);
                using (var input = SoftwareBitmap.CreateCopyFromBuffer(
                    writer.DetachBuffer(), BitmapPixelFormat.Gray8, width, height))
                {
                    var op = engine.RecognizeAsync(input);
                    var elapsed = Stopwatch.StartNew();
                    while (op.Status == AsyncStatus.Started && elapsed.ElapsedMilliseconds < 1000)
                        Thread.Sleep(2);
                    if (op.Status == AsyncStatus.Started) { op.Cancel(); return -1; }
                    if (op.Status != AsyncStatus.Completed) return -1;
                    return ParseTime(op.GetResults().Text, colon);
                }
            }
        }

        public int Read(Bitmap crop)
        {
            if (crop == null || crop.Width < 12 || crop.Height < 5) return -1;
            try
            {
                // Scale the small HUD glyphs up before binarizing so that anti-aliased
                // edges survive. Leave a clear border even for tightly selected times.
                double scale = Math.Min(320.0 / crop.Width, 168.0 / crop.Height);
                int w = Math.Max(1, (int)Math.Round(crop.Width * scale));
                int h = Math.Max(1, (int)Math.Round(crop.Height * scale));
                int width = w + 32, height = h + 32;
                using (var enlarged = new Bitmap(w, h, PixelFormat.Format32bppRgb))
                {
                    using (var g = Graphics.FromImage(enlarged))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(crop, new Rectangle(0, 0, w, h));
                    }
                    BitmapData bits = enlarged.LockBits(new Rectangle(0, 0, w, h),
                        ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                    try { Marshal.Copy(bits.Scan0, pixels, 0, w * h * 4); }
                    finally { enlarged.UnlockBits(bits); }
                }
                int high = 0, low = 255;
                for (int i = 0; i < w * h; ++i)
                {
                    int lum = (pixels[4*i] + 2*pixels[4*i+1] + pixels[4*i+2]) / 4;
                    pixels[i] = (byte)lum;
                    high = Math.Max(high, lum);
                    low = Math.Min(low, lum);
                }
                if (high < 105 || high - low < 55) return -1;

                var mono = new byte[width * height];
                for (int i = 0; i < mono.Length; ++i) mono[i] = 255;
                foreach (double fraction in Thresholds)
                {
                    int threshold = low + (int)((high - low) * fraction);
                    int dark = 0;
                    for (int y = 0; y < h; ++y)
                    for (int x = 0; x < w; ++x)
                    {
                        byte ink = pixels[y*w + x] > threshold ? (byte)0 : (byte)255;
                        if (ink == 0) dark++;
                        mono[(y+16)*width+x+16] = ink;
                    }
                    if (dark < w*h / 150 || dark > w*h * .68) continue;
                    int sec = Recognize(mono, width, height, ColonShape(mono, width, height));
                    if (sec >= 0) return sec;
                }
            }
            catch (Exception) { engine = null; } // OCR may be unavailable on some Windows installations.
            return -1;
        }
    }
}
