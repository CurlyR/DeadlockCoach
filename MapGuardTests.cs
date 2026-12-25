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
    void CheckRegistration(D.Bitmap landmarks){
        var c=new Coach();c.Init(false);c.CreateOverlay();
        foreach(int height in new[]{1080,1440,2160}){
            var box=initialMap.Box(height);
            int side=(int)Math.Round(height*.49);
            int n=box.Width;
            var frame=new ViewFrame{Height=height};
            using(var shifted=new D.Bitmap(n,n)){
                using(var g=D.Graphics.FromImage(shifted)){
                    g.Clear(D.Color.Black);
                    g.DrawImage(landmarks,-n/20,-n/40,n*95/100,n*95/100);
                }
                Assert(!GameClock.AlignedCrop(frame,shifted,box,side)&&!frame.Adjustment.IsEmpty,
                    "defer reads until the shifted crop is confirmed");
                var fit=frame.Adjustment;
                Assert(Math.Abs(fit.Left-box.Left+n/20)<=n*.009&&Math.Abs(fit.Top-box.Top+n/40)<=n*.009&&
                       Math.Abs(fit.Width-n*.95)<=n*.012,"recover translation and scale "+n+" "+fit);
                Assert(c.Calibrating(frame,1)&&c.Radar.Equals(initialMap),"one sample cannot move the minimap");
                Assert(!c.Calibrating(new ViewFrame(),1.1),"missing landmarks break the vote");
                Assert(c.Calibrating(frame,1.2)&&c.Radar.Equals(initialMap),"vote restarts");
                Assert(c.Calibrating(frame,1.5)&&c.Radar.Box(height)==fit&&c.map.Equals(initialMap),
                       "registration is shared and never edits the saved profile");
                var client=new D.Rectangle(-3840,-180,height*16/9,height);
                var pos=c.RegularLayout(client);
                fit.Offset(client.Right-side,client.Bottom-side);
                Assert(pos.Map==fit,"overlay and reader share the physical crop");
                foreach(double dpi in new[]{1.0,1.25,1.5}){
                    c.PositionOverlay(pos,dpi);
                    double x=c.overlay.Left*dpi+System.Windows.Controls.Canvas.GetLeft(c.overlayMap);
                    double y=c.overlay.Top*dpi+System.Windows.Controls.Canvas.GetTop(c.overlayMap);
                    Assert(Math.Abs(x-fit.X)<.01&&Math.Abs(y-fit.Y)<.01&&c.overlayMap.Width==fit.Width&&
                        c.overlayMap.Height==fit.Height,"registration at negative desktop origin, DPI "+dpi);
                }
                c.ForgetMap();
                Assert(c.Radar.Equals(initialMap),"previous registration cannot cross profile changes");
                var edge=new ViewFrame{Height=height};
                Assert(!GameClock.AlignedCrop(edge,shifted,new D.Rectangle(0,0,n,n),side)&&
                    edge.Alignment<0&&edge.Adjustment.IsEmpty,"never crop beyond the captured client");
            }
        }
        foreach(bool flip in new[]{false,true})for(int i=0;i<slotSites.Length;i++){
            var site=slotSites[i].Center;
            var shown=(flip?vaultReverse:vaultNormal).Transform(site);
            Assert((shown-GlyphPoint(site,flip)).Length<.01,"slot hit target and corners agree");
        }
        c.overlay.Close();
    }
    void CheckShiftedHud(string file,bool flip,int[] indices,double[] centres){
        string path=Path.Combine("eventtest",file+".jpg");
        if(!File.Exists(path))return;
        using(var image=new D.Bitmap(path)){
            var client=new D.Rectangle(0,0,image.Width,image.Height);
            var box=initialMap.Box(image.Height);
            int side=(int)Math.Round(image.Height*.49);
            var first=new OverlayLayout(client,initialMap).Map;
            var frame=new ViewFrame{Height=image.Height};
            using(var original=image.Clone(first,D.Imaging.PixelFormat.Format32bppRgb)){
                Assert(!GameClock.AlignedCrop(frame,original,box,side)&&!frame.Adjustment.IsEmpty,"translated map "+file);
            }
            var area=frame.Adjustment;
            area.Offset(client.Right-side,client.Bottom-side);
            using(var sample=image.Clone(area,D.Imaging.PixelFormat.Format32bppRgb)){
                Assert(GameClock.AlignedCrop(new ViewFrame(),sample,frame.Adjustment,side),"registration converges");
                var intel=MapIntelReader.Read(sample);
                int flags=intel.Present[flip?1:0],camps=0;
                foreach(int state in ReadCampIcons(sample,flip))if(state>0)camps++;
                Assert(flags!=0&&camps>=18,"corrected readings across map layers");
                double worst=0;
                for(int i=0;i<indices.Length;i++){
                    var p=(flip?vaultReverse:vaultNormal).Transform(slotSites[indices[i]].Center);
                    double x=area.Left-first.Left+area.Width*p.X/424-centres[2*i];
                    double y=area.Top-first.Top+area.Height*p.Y/424-centres[2*i+1];
                    worst=Math.Max(worst,Math.Sqrt(x*x+y*y));
                }
                Assert(worst<2.5,"vault centre offset "+worst);
                Console.WriteLine("Realigned map {0}: {1} camps, {2} vault positions, max error {3:F2}px",file,camps,indices.Length,worst);
            }
        }
    }
    void CheckMapGuard(){
        CheckShiftedHud("3860275398",false,new[]{7,9,10},new[]{103.5,214.5,165.6,143.9,165.6,159.4});
        CheckShiftedHud("3860275900",true,new[]{1,2,4,5,6},new[]{231.6,158.1,101.0,235.0,212.2,204.0,71.4,164.0,274.6,207.0});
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
                if(!flip)CheckRegistration(image);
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
