using System;
using System.IO;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    static int GuardVariant(D.Bitmap original,float angle,float scale,int side){
        using(var sample=new D.Bitmap(side,side))
        using(var g=D.Graphics.FromImage(sample)){
            g.TranslateTransform(side*.5f,side*.5f);g.RotateTransform(angle);
            g.ScaleTransform(scale*side/original.Width,scale*side/original.Height);
            g.DrawImage(original,-original.Width*.5f,-original.Height*.5f,original.Width,original.Height);
            return MapGuard.Inspect(sample);
        }
    }
    void CheckMapGuard(){
        Assert(MapGuard.Inspect(null)==0,"missing map");
        using(var image=new D.Bitmap(420,420))
        using(var red=new D.SolidBrush(D.Color.FromArgb(218,78,45)))
        using(var ivory=new D.SolidBrush(D.Color.FromArgb(255,239,217)))
        using(var cyan=new D.SolidBrush(D.Color.FromArgb(52,191,224)))
        using(var lime=new D.SolidBrush(D.Color.FromArgb(107,175,72)))
        using(var yellow=new D.SolidBrush(D.Color.FromArgb(255,227,66))){
            using(var g=D.Graphics.FromImage(image)){
                g.Clear(D.Color.Black);
                g.FillEllipse(red,208,10,52,52);
                g.FillEllipse(ivory,164,358,52,52);
            }
            Assert(MapGuard.Inspect(image)==0,"unrelated red and cream circles");
            using(var g=D.Graphics.FromImage(image)){
                g.Clear(D.Color.Black);
                g.FillRectangle(red,225,104,18,18);
                g.FillRectangle(cyan,181,296,18,18);
            }
            Assert(MapGuard.Inspect(image)==0,"incomplete landmarks");
            foreach(bool flip in new[]{false,true}){
                using(var g=D.Graphics.FromImage(image)){
                    g.FillRectangle(red,185,84,18,18);
                    g.FillRectangle(red,265,84,18,18);
                    g.FillRectangle(flip?lime:yellow,141,316,18,18);
                    g.FillRectangle(flip?yellow:lime,221,316,18,18);
                }
                foreach(int side in new[]{280,421,562,842}){
                    Assert(GuardVariant(image,0,1,side)==1,"aligned lane formation "+side);
                    Assert(GuardVariant(image,10,1,side)==0,"ambiguous angle "+side);
                    Assert(GuardVariant(image,44,1,side)==-1,"rotated lane formation "+side);
                    Assert(GuardVariant(image,0,1.4f,side)==-1,"enlarged lane formation "+side);
                }
            }
        }
        int count=0;
        foreach(string file in new[]{"3860245950","3860253921","3860275398","3860275900","3860308969"}){
            string path=Path.Combine("wavetest",file+".png");
            if(!File.Exists(path))continue;
            using(var map=new D.Bitmap(path)){
                Assert(MapGuard.Inspect(map)==1,"aligned minimap "+file);
                Assert(GuardVariant(map,45,1,421)==-1,"rotated minimap "+file);
                Assert(GuardVariant(map,0,1.3f,421)==-1,"enlarged minimap "+file);
                count++;
            }
        }
        Console.WriteLine("Map alignment checks passed synthetic cases and {0} optional map crops",count);
    }
 }
}
