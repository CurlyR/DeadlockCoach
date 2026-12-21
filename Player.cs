using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach
{
    internal static class Player
    {
        private static readonly PointF Unknown = new PointF(-1, -1);

        // The local player's marker is a bright green iris around a dark
        // pupil. Lane lines, camps and shops are green too, but lack the iris.
        // Sample several marker sizes to allow for resolution and HUD scale.
        public static PointF Locate(Bitmap fullMap)
        {
            if (fullMap == null) return Unknown;
            int w = fullMap.Width, h = fullMap.Height;
            int size = Math.Min(w,h);
            if (size < 120 || Math.Max(w,h) > 4096) return Unknown;
            byte[] data = new byte[w*h*4];
            var rect = new Rectangle(0,0,w,h);
            BitmapData bits = fullMap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                if (bits.Stride == w*4)
                    Marshal.Copy(bits.Scan0, data, 0, data.Length);
                else
                    for (int y = 0; y < h; ++y)
                        Marshal.Copy(IntPtr.Add(bits.Scan0, y*bits.Stride), data, y*w*4, w*4);
            }
            finally { fullMap.UnlockBits(bits); }

            // Only saturated green pixels are used as possible ring edges.
            var candidates = new int[Math.Max(64, w*h/14)];
            int count = 0;
            for (int i = 0; i < data.Length; i+=4)
            {
                int g = data[i+1];
                if (g < 170 || g-data[i] < 74 || g-data[i+2] < 61) continue;
                if (count >= candidates.Length) return Unknown;
                candidates[count++] = i/4;
            }
            if (count < 9) return Unknown;

            int firstRadius = Math.Max(2,(int)Math.Round(size*.009));
            int lastRadius = Math.Max(3,(int)Math.Round(size*.018));
            int bestScore = 0, bestX = -1, bestY = -1, otherScore = 0;
            var ring = new int[16];
            var edge = new int[16];
            for (int r = firstRadius; r <= lastRadius; ++r)
            {
                for (int k = 0; k < 16; ++k)
                {
                    double a = k*Math.PI/8;
                    double x = Math.Cos(a)*r, y = Math.Sin(a)*r;
                    ring[k] = 4*((int)Math.Round(x)+w*(int)Math.Round(y));
                    edge[k] = 4*((int)Math.Round(x*1.78)+w*(int)Math.Round(y*1.78));
                }
                int pad = 2*r+1;
                for (int j = 0; j < count; ++j)
                {
                    // Seed from two perpendicular sides, so the tip of the
                    // facing arrow or an overlapping ping may hide one side.
                    int px = candidates[j]%w, py = candidates[j]/w;
                    for (int side = 0; side < 2; ++side)
                    {
                        int x = px - (side == 0 ? r : 0);
                        int y = py - (side == 1 ? r : 0);
                        if (x < pad || y < pad || x >= w-pad || y >= h-pad) continue;
                        int c = 4*(x+w*y);
                        if (data[c+1] > 100 || data[c] > 135 || data[c+2] > 160) continue;
                        int hits = 0, intensity = 0, outer = 0, lime = 0, vivid = 0;
                        for (int k = 0; k < 16; ++k)
                        {
                            int p = c+ring[k], green = data[p+1];
                            lime += green-data[p];
                            int excess = Math.Min(green-data[p],green-data[p+2]);
                            if (green < 125 || excess < 40) continue;
                            hits++;
                            if (green >= 190 && green-data[p] > 85) vivid++;
                            intensity += green + excess;
                            int q = c+edge[k];
                            if (data[q+1] < green-38) outer++;
                        }
                        if (vivid < 5 || hits < 8 || outer < 6 || intensity < 2000 || lime < 1200) continue;
                        int score = intensity + 50*outer - 4*data[c+1];
                        // If two different map locations both resemble the eye,
                        // prefer no reading to choosing an unrelated marker.
                        if (bestX >= 0 && (Math.Abs(x-bestX) > pad || Math.Abs(y-bestY) > pad))
                            otherScore = Math.Max(otherScore,Math.Min(score,bestScore));
                        if (score > bestScore) { bestScore = score; bestX = x; bestY = y; }
                    }
                }
            }
            if (bestScore < 3000 || otherScore > .85*bestScore) return Unknown;
            return new PointF((bestX+.5f)/w,(bestY+.5f)/h);
        }
    }
}
