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
    // Reads the large spendable balance only. The smaller haunted amount is
    // part of that balance, so it must never be added again.
    internal sealed class SoulReader
    {
        private OcrEngine engine;
        // Each serialized reader owns bounded scratch for the 400 x 220 crop.
        private byte[] pixels, inkMask;
        public bool NoEngine {get;private set;}

        private static int Parse(string text)
        {
            if (String.IsNullOrWhiteSpace(text) || text.Length > 14) return -1;
            text = Regex.Replace(text.Normalize(NormalizationForm.FormKC), @"[\s,\.']", "");
            text = text.Replace('O','0').Replace('I','1').Replace('l','1');
            if (text == "000") return 0;
            if (!Regex.IsMatch(text, @"^(0|[1-9][0-9]{0,4})$")) return -1;
            return int.Parse(text);
        }

        private int Recognize(byte[] mono, int width, int height)
        {
            if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null){
                foreach(var language in OcrEngine.AvailableRecognizerLanguages){
                    engine=OcrEngine.TryCreateFromLanguage(language);
                    if(engine!=null)break;
                }
            }
            NoEngine=engine==null;
            if(NoEngine)return -1;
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
                    return Parse(op.GetResults().Text);
                }
            }
        }

        // The large digits are normally mint, sometimes pink or briefly gold.
        // Extract their bounding rectangle, excluding the currency icon at the
        // left, localized unit text and the smaller red number underneath.
        private int ReadMask(byte[] src, int w, int h, int threshold)
        {
            if (inkMask == null) inkMask = new byte[400*220];
            byte[] mask = inkMask;
            Array.Clear(mask,0,w*h);
            int[] top = new int[w], bottom = new int[w];
            int count = 0;
            for (int x = 0; x < w; x++)
            {
                top[x] = h;
                for (int y = 0; y < h; y++)
                {
                    int i = (y*w+x)*4;
                    int b = src[i], g = src[i+1], r = src[i+2];
                    int light = (r+2*g+b)/4;
                    bool ink = threshold == 0
                        ? r >= 202 && g >= 203 && b < 195
                        : g >= 180 && light >= threshold && b >= 145 && r >= 115;
                    if (!ink) continue;
                    mask[y*w+x] = 1;
                    top[x] = Math.Min(top[x],y);
                    bottom[x] = y;
                    count++;
                }
            }
            if (count < w*h/160 || count > w*h*.62) return -1;
            int left = w, right = -1, y0 = h, y1 = -1;
            for (int x = 0; x < w; x++)
            {
                if (top[x] == h) continue;
                int a = x, first = top[x], last = bottom[x];
                while (x+1 < w && top[x+1] < h)
                {
                    ++x;
                    first = Math.Min(first,top[x]);
                    last = Math.Max(last,bottom[x]);
                }
                int span = last - first + 1, width = x - a + 1;
                if (span < h*.225 || span < 5 || width < span*.205 || width > span*4.5) continue;
                if (a <= 1 && width < w*.09) continue;
                if (left < w && (Math.Abs(first-y0) > span*.35 || Math.Abs(last-y1) > span*.35)) continue;
                left = Math.Min(left,a);
                right = x;
                y0 = Math.Min(y0,first);
                y1 = Math.Max(y1,last);
            }
            if (left >= right || y0 >= y1) return -1;
            // If a similarly tall glyph was clipped by the segmentation, do
            // not report a partial amount as an affordable purchase.
            for (int x = Math.Max(1,w/10); x < w; x++)
            {
                if ((x >= left && x <= right) || top[x] == h) continue;
                if (bottom[x]-top[x] >= .75 * (y1-y0+1)) return -1;
            }
            int gh = y1-y0+1, gw = right-left+1;
            if (gw > gh*5 || gw < gh*.22) return -1;

            // Scale to a constant glyph height, leaving a white margin.
            const int height = 88;
            int outw = (int)Math.Round(50.0*gw/gh);
            int widthOut = outw+40;
            var mono = new byte[widthOut*height];
            for (int i = 0; i < mono.Length; ++i) mono[i] = 255;
            for (int x = 0; x < outw; x++)
            for (int y = 0; y < 50; y++)
            {
                int sx = left + (int)((x+.5)*gw/outw);
                int sy = y0 + (int)((y+.5)*gh/50);
                if (mask[sy*w+sx] > 0) mono[(y+19)*widthOut+x+20] = 0;
            }
            // Some language packs ignore single glyphs. Repeat that one glyph
            // to form a word, then require all three readings to agree.
            if (gw < gh*.93)
            {
                int wide = 40 + 3*outw + 16;
                var repeated = new byte[wide*height];
                for(int i = 0; i < repeated.Length; i++) repeated[i] = 255;
                for(int y = 0; y < height; y++)
                for(int copy = 0; copy < 3; copy++)
                    System.Buffer.BlockCopy(mono, y*widthOut+20, repeated, y*wide+20+copy*(outw+8), outw);
                int value = Recognize(repeated,wide,height);
                return value >= 0 && value <= 999 && value % 111 == 0 ? value/111 : -1;
            }
            int parsed = Recognize(mono,widthOut,height);
            if (parsed < 0) return -1;
            int digits = parsed.ToString().Length;
            return gw > gh*(digits*1.12+.20) || gw < gh*digits*.36 ? -1 : parsed;
        }

        public int Read(Bitmap crop)
        {
            if (crop == null || crop.Width < 5 || crop.Height < 6) return -1;
            try
            {
                double scale = Math.Min(400.0/crop.Width, 220.0/crop.Height);
                int w = Math.Max(1,(int)Math.Round(scale*crop.Width));
                int h = Math.Max(1,(int)Math.Round(scale*crop.Height));
                if (pixels == null) pixels = new byte[4*400*220];
                byte[] src = pixels;
                using (Bitmap enlarged = new Bitmap(w,h,PixelFormat.Format32bppRgb))
                {
                    using (var g = Graphics.FromImage(enlarged))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(crop, new Rectangle(0,0,w,h));
                    }
                    var bits = enlarged.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
                    try { Marshal.Copy(bits.Scan0,src,0,4*w*h); }
                    finally { enlarged.UnlockBits(bits); }
                }
                // Test the transient gold digits before the pale green filters,
                // to exclude their bright outline from the mask.
                foreach (int threshold in new[] { 0, 195, 181, 208 })
                {
                    int value = ReadMask(src,w,h,threshold);
                    if (value >= 0) return value;
                }
            }
            catch (Exception) { engine = null; }
            return -1;
        }
    }
}
