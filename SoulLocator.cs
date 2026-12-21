using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach
{
    internal static class SoulLocator
    {
        // Sample the two opposing curls, middle bars and clear regions of
        // the mint or pink currency mark. Coordinates are relative to
        // its upper tip, in units of 1/36 of the symbol height.
        private static readonly int[] Ink = {
            0,2, -3,5, 1,5, -5,8, -2,9, 1,11, 4,13,
            -8,14, -10,17, -9,20, -4,16, -2,17, 5,17,
            3,21, -6,23, -3,25, 0,27, -2,30, -5,31, -4,33
        };
        private static readonly int[] Clear = {
            -10,4, -6,2, 5,3, 5,8, -10,9, -1,13,
            -13,16, -13,20, 0,23, 5,26, -10,27,
            4,30, -10,33, 0,34, -3,38, 0,-3
        };

        public static Rectangle Find(Bitmap area, int h)
        {
            if (area == null || h < 400 || h > 10000) return Rectangle.Empty;
            int w = area.Width, rows = area.Height;
            if (w < 20 || rows < 12 || (long)w*rows > 8000000) return Rectangle.Empty;
            byte[] pixels = new byte[w*rows*4];
            var bounds = new Rectangle(0,0,w,rows);
            var bits = area.LockBits(bounds,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try
            {
                for (int y=0; y<rows; y++)
                    Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),pixels,y*w*4,w*4);
            }
            finally { area.UnlockBits(bits); }
            byte[] mask = new byte[w*rows];
            int colored = 0;
            for(int i=0; i<mask.Length; i++)
            {
                int r=pixels[4*i+2], g=pixels[4*i+1], b=pixels[4*i];
                bool mint = g>185 && g-r>36 && b>145 && g+16>b && r>80;
                bool rose = r>202 && g>155 && b>175 && b>g && r-g>23;
                if(mint || rose) { mask[i]=2; colored++; }
                else if(r>=207 && g>=203 && b<196) mask[i]=1;
            }
            if (colored<20 || colored>mask.Length/4) return Rectangle.Empty;

            int best=0;
            Rectangle result=Rectangle.Empty;
            // Search at the bright leading edge, not at every screen pixel.
            int first=(int)Math.Round(.024*h), last=(int)Math.Round(.044*h);
            for(int dh=first; dh<=last; dh+=Math.Max(1,h/700))
            {
                double scale=dh/36.0;
                int[] ink=Offsets(Ink,scale,w), clear=Offsets(Clear,scale,w);
                int top=(int)Math.Ceiling(4*scale), left=(int)Math.Ceiling(14*scale);
                int maxY=rows-(int)Math.Ceiling(39*scale);
                int maxX=w-(int)Math.Ceiling(42*scale);
                for(int y=top; y<maxY; y++)
                for(int x=left; x<maxX; x++)
                {
                    int p=y*w+x;
                    if(mask[p]!=2 || mask[p-w]==2) continue;
                    int hits=0;
                    for(int j=0;j<ink.Length;j++)
                        if(mask[p+ink[j]]==2) hits++;
                    if(hits<16) continue;
                    int gaps=0;
                    for(int j=0;j<clear.Length;j++)
                        if(mask[p+clear[j]]!=2) gaps++;
                    int score=hits+gaps;
                    if(gaps<13 || score<31 || score<=best) continue;

                    // At least one sizeable digit must follow the currency sign.
                    int x0=x+(int)Math.Round(9*scale);
                    int mid=y+dh/2, digitRows=0, digitPixels=0;
                    int right=Math.Min(w,x0+(int)Math.Round(28*scale));
                    for(int line=y;line<y+dh;line++)
                    {
                        int before=digitPixels;
                        for(int col=x0;col<right;col++)
                            if(mask[line*w+col]>0) digitPixels++;
                        if(digitPixels>before) digitRows++;
                    }
                    if(digitRows<dh*.39 || digitPixels<dh*dh*.056) continue;
                    int height=(int)Math.Round(dh*1.50);
                    Rectangle crop=new Rectangle(x0,mid-height/2,(int)Math.Round(dh*3.12),height);
                    crop.Intersect(bounds);
                    if(crop.Width<2.4*dh || crop.Height<dh) continue;
                    result=crop; best=score;
                }
            }
            return result;
        }

        private static int[] Offsets(int[] points, double scale, int stride)
        {
            int[] offsets=new int[points.Length/2];
            for(int i=0;i<offsets.Length;i++)
                offsets[i]=(int)Math.Round(points[2*i]*scale)+(int)Math.Round(points[2*i+1]*scale)*stride;
            return offsets;
        }
    }
}
