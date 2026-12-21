using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;

namespace LaneCoach {
 partial class Coach {
    void CheckAutoEvents(){
        bool active;
        Assert(EventHud.BoostCaption("Zip Boost COOLDOWN 215s",out active)==215&&!active,"zip cooldown label");
        Assert(EventHud.BoostCaption("Zip Boost\nACTIVE 30s",out active)==358&&active,"boost activity");
        foreach(string invalid in new[]{"Zip Boost READY","COOLDOWN 122s","Zip Boost ACTIVE 40s","Zip Boost COOLDOWN 365s","Zip Boost 12"}){
            Assert(EventHud.BoostCaption(invalid,out active)<0&&!active,"no inferred use from "+invalid);
        }
        var line=new EventTrack();
        Assert(line.Confirm(10,20,1)<0&&line.Confirm(11,20,2)<0&&line.Confirm(12,20,3)<0,"static number ignored");
        Assert(line.Confirm(13,55,4)<0&&line.Confirm(14,54,5)==68&&line.Confirm(18,50,9)<0,"countdown stability");
        var probe=new Coach{foreground=true};
        var o=probe.objectives;
        probe.clock.Set(801,false,probe.Now);
        probe.ApplyEvents(new EventSample{Boost=195,Boss=308,Crystal=121,Death=21},800,probe.Now-.8);
        Assert(!probe.Respawning&&o.Respawn<0&&o.BoostDue==360&&o.RejuvEnd<0,"ignore single frame");
        probe.ApplyEvents(new EventSample{Boost=194,Boss=307,Crystal=120,Death=20},801,probe.Now);
        Assert(o.BoostDue==995&&o.Respawn==1108&&o.RejuvEnd==921&&probe.RespawnLeft==20,"separate timer confirmations");
        Assert(o.Count==0&&o.Kill<0&&o.Landing(802)==""&&o.Crystal<0&&probe.AutoTag(4)=="자동","no invented kill time or count");
        probe.ClearAutoEvents();Assert(!probe.Respawning&&o.Respawn==1108,"focus break hides death but preserves anchors");
        o.ReadEnd(4,806,986,false);
        Assert(o.RejuvEnd==921,"later charges do not reset time");
        o.CheckCoverage(808);
        Assert(o.RejuvEnd<0,"withdraw buff if the charge display disappears");
        o.ReadEnd(4,809,989,false);
        Assert(o.RejuvEnd<0,"cannot restart after missing charge signal");
        o.ReadEnd(4,809,921,false);
        Assert(o.RejuvEnd==921,"matching charge signal recovers");
        o.Clear(4);probe.EventEdited(4);
        probe.ApplyEvents(new EventSample{Crystal=111},810,probe.Now);
        probe.ApplyEvents(new EventSample{Crystal=110},811,probe.Now+.8);
        Assert(o.RejuvEnd<0,"respect manual erase");
        o.Record(2,812,0);probe.EventEdited(2);
        o.ReadEnd(2,814,1171,false);
        Assert(o.LastBoost==812&&o.BoostDue==1172&&probe.AutoTag(2)=="","protect manual boost");
        o.Record(3,820,2);probe.EventEdited(3);o.ReadEnd(3,824,1222,false);
        Assert(o.Kill==820&&o.Count==2&&o.Respawn==1180,"manual boss sequence");
        o.Reset();probe.ResetAutoEvents();o.ReadEnd(2,381,729,true);
        Assert(o.Boost(381).Contains("가속 중")&&o.Boost(402).Contains("대기"),"active and cooldown distinct");
        o.Rewind(350);Assert(!o.Automatic(2)&&o.Respawn<0,"rewind clears future observations");
        var read=new EventHud();
        using(var blank=new Bitmap(300,176)){
            using(var g=Graphics.FromImage(blank))g.Clear(Color.FromArgb(255,86,86));
            Assert(read.DeathSeconds(blank)<0,"flat red is not death");
        }
        using(var icon=new Bitmap(45,45)){
            Assert(read.ZipCooldown(icon)<0,"no unlabeled cooldown");
        }
        // These optional public HUD stills are not distributed.
        int checkedScreens=0;
        foreach(string id in new[]{"3860245950","3860253921","3860275398","3860275900","3860308969","3860313141","3860331472","3860335744","slots-1080","slots-1440"}){
            string file=id.StartsWith("slots")?id+".jpg":Path.Combine("eventtest",id+".jpg");
            if(!File.Exists(file))continue;
            using(var image=new Bitmap(file)){
                var sample=read.Measure(image.Width,image.Height,initialMap,true,true,true,
                    rect=>image.Clone(rect,PixelFormat.Format32bppRgb));
                int expected=id=="3860245950"?21:id=="3860331472"?5:-1;
                Assert(sample.Death==expected,"respawn image "+id+" read "+sample.Death);
                Assert(sample.Boost<0&&sample.Crystal<0&&sample.Boss<0,"no unrelated timers "+id);
                checkedScreens++;
            }
        }
        Console.WriteLine("Auto event debounce, expiry, corrections and {0} optional HUD samples passed",checkedScreens);
    }
 }
}
