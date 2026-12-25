using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach
{
    // Only the visible minimap is inspected. No inference about fogged positions.
    internal static class Visitors
    {
        const int Size = 420, Mid = Size/2;
        const int Steps = 48, MapRadius = 184;
        static readonly PointF[] None = new PointF[0];

        // Sampling rings from the core to the outside of a normal HUD portrait.
        static int[] Ring(double radius)
        {
            int[] a = new int[Steps];
            for (int i=0; i<Steps; ++i) {
                double angle = i * (Math.PI * 2 / Steps);
                a[i] = (int)Math.Round(Math.Cos(angle)*radius)
                     + (int)Math.Round(Math.Sin(angle)*radius) * Size;
            }
            return a;
        }
        static readonly int[] Core=Ring(5), Outside=Ring(15);
        static readonly int[] Inner=Ring(10), Rim=Ring(11.5), Edge=Ring(12.5);
        struct Hit { public int X,Y,Score; }

        public static PointF[] Find(Bitmap fullMap)
        {
            if (fullMap==null || fullMap.Width<128 || fullMap.Height<128) return None;
            using (var work = MapBuffers.Rent()) return FindPortraits(fullMap,work);
        }

        static PointF[] FindPortraits(Bitmap fullMap,MapBuffers work)
        {
            byte[] pixels = work.Pixels(Size*Size*4);
            using(var map=new Bitmap(Size,Size,PixelFormat.Format32bppArgb)) {
                var rect = new Rectangle(0,0,Size,Size);
                using(var graphics = Graphics.FromImage(map)) {
                    graphics.DrawImage(fullMap,rect,0,0,fullMap.Width,fullMap.Height,GraphicsUnit.Pixel);
                }
                var data=map.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { Marshal.Copy(data.Scan0,pixels,0,Size*Size*4); }
                finally { map.UnlockBits(data); }
            }
            var mask = work.Mask(Size*Size);
            int vivid=0;
            for (int i=0; i<Size*Size; i++) {
                int j=i*4, r=pixels[j+2], g=pixels[j+1], b=pixels[j];
                if (r<137 || r-g<78 || r-b<94 || g>125 || b>119) continue;
                // The hero badge is more saturated than lane diamonds and creeps.
                bool orangeRed = r-g>=143 && r-b>=188 && g>=23;
                bool crimson = r-g>=172 && r-b>=140 && b>=24;
                if (r>=198 && (orangeRed || crimson)) { mask[i]=2; vivid++; }
                else mask[i]=1;
            }
            if(vivid<15 || vivid>10000) return None;

            var hits = new List<Hit>();
            for (int y=Mid-MapRadius; y<=Mid+MapRadius; y++) {
                int span=(int)Math.Sqrt(MapRadius*MapRadius-(y-Mid)*(y-Mid));
                for (int x=Mid-span; x<=Mid+span; x++) {
                    int p=y*Size+x;
                    int test=0;
                    for(int i=0;i<Steps;i+=4) test+=mask[p+Rim[i]];
                    if(test<7) continue;
                    int red=0, bright=0, outer=0, core=0, sectors=0, lo=765, hi=0;
                    int lastSector=-1;
                    for(int i=0;i<Steps;i++) {
                        int m=Math.Max(mask[p+Inner[i]],Math.Max(mask[p+Rim[i]],mask[p+Edge[i]]));
                        if(m>0) {
                            red++;
                            int sector=i/(Steps/4);
                            if (sector!=lastSector) { sectors++; lastSector=sector; }
                        }
                        if(m==2) bright++;
                        if(mask[p+Outside[i]]>0) outer++;
                        if((i%3)==0) {
                            int t=p+Core[i];
                            if(mask[t]>0) core++;
                            int l=pixels[t*4]+pixels[t*4+1]+pixels[t*4+2];
                            lo=Math.Min(lo,l);
                            hi=Math.Max(hi,l);
                        }
                    }
                    // Reject solid shapes, pings, creep chains, and empty rings.
                    if(red<24 || bright<10 || sectors<3 || outer>17 || core>10 || hi-lo<100) continue;
                    if(core>5 && bright*5<red*2) continue;
                    int score=red+bright-outer-core;
                    if(score>=32) hits.Add(new Hit {X=x,Y=y,Score=score});
                }
            }
            // Merge nearby hypotheses for the same visible circle.
            hits.Sort(delegate(Hit a, Hit b) { return b.Score.CompareTo(a.Score); });
            var keep=new List<Hit>();
            foreach(var hit in hits) {
                bool duplicate=false;
                foreach(var old in keep) {
                    var dx=hit.X-old.X; var dy=hit.Y-old.Y;
                    if(dx*dx+dy*dy<16*16) {duplicate=true;break;}
                }
                if(!duplicate) keep.Add(hit);
                if(keep.Count==6) break;
            }
            var result=new PointF[keep.Count];
            for(int n=0;n<keep.Count;n++) result[n]=new PointF((keep[n].X+.5f)/Size,(keep[n].Y+.5f)/Size);
            return result;
        }
    }
}
