using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckMapIntel(){
        Assert(MapIntelReader.Read(null)==null,"missing map");
        var location=SoloPosition(5,false);
        Assert((SoloPosition(5,true)-slotTurn.Transform(location)).Length<.1,"team orientation");
        using(var map=new D.Bitmap(424,424)){
            int x=(int)location.X,y=(int)location.Y;
            var blank=MapIntelReader.Read(map);
            Assert(blank.Present[0]==0&&!blank.Base&&blank.Walkers==0&&blank.Guardians==0,"no invented markers");
            using(var g=D.Graphics.FromImage(map)){
                g.Clear(D.Color.FromArgb(24,36,32));
                g.DrawRectangle(D.Pens.Silver,x-3,y-3,6,6);
                g.FillRectangle(D.Brushes.Silver,x-1,y-1,2,2);
                g.FillPolygon(D.Brushes.Yellow,new[]{new D.Point(68,236),new D.Point(77,245),
                    new D.Point(68,254),new D.Point(59,245)});
            }
            var found=MapIntelReader.Read(map);
            Assert((found.Present[0]&32)!=0&&found.Guardians==1,"vault shape and friendly diamond");
            using(var g=D.Graphics.FromImage(map))g.FillEllipse(D.Brushes.OrangeRed,x-10,y-10,20,20);
            found=MapIntelReader.Read(map);
            Assert(((found.Present[0]|found.Empty[0])&32)==0,"occluded vault is unknown");
        }
        string[] files={"3860245950","3860253921","3860275398","3860275900","3860308969"};
        int tested=0;
        for(int i=0;i<files.Length;i++){
            string path=Path.Combine("wavetest",files[i]+".png");
            if(!File.Exists(path))continue;
            using(var image=new D.Bitmap(path)){
                var ev=MapIntelReader.Read(image);
                Assert(i>=2||((ev.Present[1]&32)!=0&&ev.Base),"visible single vault "+files[i]);
                if(i==4)Assert(ev.Walkers==7&&ev.Base&&ev.Present[1]==0,"walkers and base");
            }
            tested++;
        }
        var laneSeen=new LaneVisibility();
        var moving=new LaneVisibility();
        for(int i=0;i<5;i++){laneSeen.Observe(2,3,i*.25);moving.Observe(2,3,i*.25);}
        for(int i=5;i<11;i++){laneSeen.Observe(1,2,i*.25);moving.Observe(1,3,i*.25);}
        Assert(laneSeen.Count(2.6)==1&&moving.Count(2.6)==0,"missing vs lane change");
        laneSeen.Observe(2,3,2.75);Assert(laneSeen.Count(2.8)==0,"return dismisses alert");
        var probe=new Coach{foreground=true,directionVotes=-4};
        probe.latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);
        probe.mapH=1080;probe.goodTime=probe.Now;
        var layer=new Canvas{Name="IntelSites"};
        probe.clock.Set(589,true,probe.Now);
        probe.PaintIntel(layer,579,true);Assert(layer.Children.Count==0,"no early bridge labels");
        probe.PaintIntel(layer,580,true);Assert(layer.Children.Count==2,"two bridge labels");
        probe.PaintIntel(layer,600,true);Assert(layer.Children.Count==0,"hide bridge countdown at spawn");
        probe.showTunnels=true;probe.PaintIntel(layer,600,true);
        Assert(layer.Children.Count==19,"underground entrances");
        probe.showingRisk=true;probe.PaintIntel(layer,590,true);
        Assert(layer.Children.Count==0,"risk above tunnels and bridges");
        probe.showingRisk=false;probe.showTunnels=false;
        double epoch=probe.Now-3;
        probe.clock.Set(600,true,epoch);
        var frame=new ViewFrame{Intel=new MapEvidence{Guardians=3,Walkers=7,Base=true},Alignment=1,Flip=0};
        Action<int,bool,bool,int> sample=(step,present,empty,distance)=>{
            frame.Me=new D.PointF((float)((location.X-distance)/424),(float)(location.Y/424));
            frame.Intel.Present[0]=64+(present?32:0);frame.Intel.Empty[0]=empty?32:0;
            double stamp=epoch+step*.25;
            probe.ObserveSlotPosition(frame.Me,stamp);probe.ObserveIntel(frame,stamp);
        };
        sample(0,true,false,40);sample(1,true,false,30);
        sample(2,false,false,10);sample(3,false,false,5);sample(4,false,false,3);sample(5,false,false,10);
        sample(6,false,false,21);sample(7,false,false,26);sample(8,false,false,28);
        Assert(probe.slotDue[5]==0,"overlap or absence never starts a timer");
        sample(9,false,true,31);sample(10,false,true,35);sample(11,false,true,39);
        Assert(probe.EstimatedSlot(5)&&probe.slotDue[5]==901&&probe.StructureHint.Contains("워커 3"),"inferred solo clear");
        probe.SlotEdited(5);probe.slotDue[5]=903;
        for(int i=12;i<19;i++)sample(i,true,false,33);
        Assert(!probe.EstimatedSlot(5)&&probe.slotDue[5]==903,"preserve manual record");
        probe.ResetIntel();Assert(probe.StructureHint==""&&probe.MissingHint=="","clear stale evidence");
        Console.WriteLine("Map hints, occlusion, manual record and confidence checks passed, {0} optional maps",tested);
    }
 }
}
