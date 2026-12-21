using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckNewFeatures(){
        CheckVitalsReader();CheckLoot();CheckMapGuard();CheckPlan();
        CheckTimers();CheckReadings();CheckProfiles();CheckHudExamples();
        Reset();ChooseMode(false);ChooseShop(ShopMode.Manual);
        Console.WriteLine("HUD stability, timers, warning priority and local profile round trips passed");
    }
    void CheckHudExamples(){
        foreach(int height in new[]{1080,1440}){
            string file="slots-"+height+".jpg";
            if(!File.Exists(file))continue;
            var sample=new VitalsSample();
            using(var source=new D.Bitmap(file)){
                Func<int,int> px=v=>(int)Math.Round(v*(height/1080.0));
                Func<int,int,int,int,int,D.Bitmap> crop=(offset,x,y,w,h)=>source.Clone(
                    new D.Rectangle(offset+px(x),px(y),px(w),px(h)),D.Imaging.PixelFormat.Format32bppRgb);
                using(var teams=crop(source.Width/2,-106,44,212,36))
                using(var cash=crop(0,74,867,170,75))
                using(var health=crop(0,405,650,140,290))
                    VitalsReader.Measure(sample,teams,cash,health);
            }
            Console.WriteLine("HUD {0}p · {1} / {2} · HP {3}% · at risk {4}",height,sample.Allies,sample.Enemies,sample.Health,sample.Unsecured);
            Assert(sample.Health>=98&&sample.Allies>0&&sample.Enemies>0,"public HUD sample "+height);
        }
    }
    void CheckTimers(){
        var o=new ObjectiveClocks();
        o.Record(2,359,0);Assert(o.LastBoost<0&&o.Boost(360).Contains("확인"),"no assumed boost");
        o.Record(2,360,0);o.Record(2,365,0);
        Assert(o.LastBoost==360&&o.Boost(381).Contains("00:11")&&o.Boost(392).Contains("05:28")&&
            o.Boost(720).Contains("예상"),"duration, cooldown and repeat guard");
        o.Record(3,705,0);o.Record(3,706,0);
        Assert(o.Respawn==1125&&o.Count==1&&o.Crystal<0,"first respawn separate from capture");
        Assert(o.Landing(711).Contains("1초")&&o.Landing(712).Contains("근접"),"estimated crystal landing");
        o.Record(4,714,0);Assert(o.Landing(714)=="","claim ends landing reminder");int left;
        Assert(o.RejuvEnd==894&&o.Nearest(880,out left).Contains("소생")&&left==14,"expiry");
        o.Record(3,1125,0);Assert(o.Respawn==1485&&o.Count==2&&o.Crystal<0,"second kill");
        o.Record(3,1485,0);Assert(o.Respawn==1785&&o.Count==3,"later boss");
        o.Rewind(100);Assert(o.Respawn<0&&o.LastBoost<0,"rewind recorded events");
        o.Record(3,1500,2);Assert(o.Respawn==1860,"missed kill override");
        o.Clear(3);o.Record(4,1200,0);Assert(o.Respawn<0&&o.RejuvEnd==1380,"capture only");
    }
    void CheckReadings(){
        Assert(StableVitals.Deficit(2600,600,2400)==400&&StableVitals.Deficit(2300,600,2400)==0&&
           StableVitals.Deficit(2600,3000,2400)==0&&StableVitals.Deficit(2600,200,2400)==0,"unsecured risk boundaries");
        var value=new VitalsSample{Health=33,Allies=46000,Enemies=50000,Unsecured=600};
        vitals.Observe(value,3);Assert(vitals.Reading.Allies<0,"two samples required");
        vitals.Observe(value,3.5);Assert(vitals.Reading.Health==33&&vitals.Reading.Unsecured==600&&
           vitals.Reading.Allies==46000&&!vitals.Fresh(6),"stable and fresh");
        vitals.Observe(new VitalsSample{Health=40,Allies=83000,Enemies=50000,Unsecured=0},4);
        Assert(vitals.Reading.Health<0&&vitals.Reading.Unsecured<0&&vitals.Reading.Allies<0,"ignore inconsistent values");
        Reset();ChooseMode(true);
        clock.Set(925,false,Now);manualPrice=2400;ChooseShop(ShopMode.Manual);
        manualCash=true;balance=2600;Render(true);OpenTools();
        Get<TextBox>("EnterHealth").Text="30";Get<TextBox>("EnterRisk").Text="600";
        Get<TextBox>("EnterTeam").Text="46000";Get<TextBox>("EnterEnemy").Text="50000";
        SetVitals();Get<TextBox>("EventStamp").Text="12:00";RecordNow(2,false);
        Get<TextBox>("EventStamp").Text="14:23";RecordNow(3,false);
        Get<TextBox>("EventStamp").Text="14:34";RecordNow(4,false);
        Assert(objectives.Kill==863&&objectives.Crystal==874&&objectives.LastBoost==720,"manual timestamps");
        Shot("tools");ClosePanel();
        Assert(LowHealth&&Shortfall==400&&Txt("TeamGap").Text.Contains("8%")&&
            Txt("Behind").FontWeight==FontWeights.Bold,"manual HUD");
        clock.Set(925,true,Now);Render(true);PaintOverlay(925,true);
        Assert(overlaySlots.Visibility==Visibility.Collapsed&&overlayPins.Children.Count==0&&
            ((TextBlock)liveCard.FindName("Action")).Text.Contains("회복"),"health above farming");
        Shot("coaching");OverlayShot("low-health",diagram);
        DisplayVitals(925);
        Assert(Txt("Buy").Text.Contains("400"),"unsecured amount counted only once");
        latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);mapH=1080;goodTime=Now;
        directionVotes=flipped?3:-3;
        var frame=new ViewFrame{Me=new D.PointF(125f/424,241f/424),BridgeMask=1};
        ObserveLoot(frame,Now-.27);ObserveLoot(frame,Now);
        Render(true);PaintOverlay(925,true);
        Assert(overlayLoot.Children.Count==1&&overlaySlots.Visibility==Visibility.Collapsed,"healing only in live card");
        OverlayShot("near-snack",diagram);
        tracking=false;movement.AlertUntil=Now+5;movement.Message="왼쪽 적 접근";
        Render(true);PaintOverlay(925,true);
        Assert(showingRisk&&overlayLoot.Children.Count==0&&((TextBlock)liveCard.FindName("Action")).Text.Contains("후퇴")&&
          !Txt("WarningTitle").Text.Contains("체력"),"roam priority");
        tracking=true;entered.Health=65;movement.AlertUntil=-100;Render(true);PaintOverlay(925,true);
        Assert(((TextBlock)liveCard.FindName("Action")).Text.Contains("400"),"risk shown after health recovers");
        guardVotes=0;GuardMap(-1);Assert(!MapSuspended,"guard debounce");GuardMap(-1);Assert(MapSuspended,"rotating");
        GuardMap(0);GuardMap(1);GuardMap(1);Assert(!MapSuspended,"normal alignment restored");
        Reset();Assert(!LowHealth&&AtRisk<0&&teamNote==""&&objectives.Respawn<0,"clear new match");
        manualPrice=800;ChooseShop(ShopMode.Manual);
    }
    void CheckProfiles(){
        var savedFolder=profileFolder;var oldResolution=resolution;
        string testFolder=Path.GetFullPath("test-hud-"+Guid.NewGuid().ToString("N"));
        profileFolder=testFolder;
        resolution=new D.Size(1920,1080);
        var first=ProfileFile;
        try{
            LoadProfile(0);SaveProfile();Assert(File.Exists(first),"local profile created");
            LoadProfile(1);editMoney=false;Calibrate(-1,1,0);
            var moved=map;editMoney=true;Calibrate(1,0,1);
            editExtra=1;Calibrate(1,2,1);editExtra=2;Calibrate(1,-1,-1);
            slotDisplay=SlotDisplay.Always;lootMode=3;returnOn=false;SaveProfile();
            string settings=SerializeProfile();
            LoadProfile(0);Assert(map.Equals(initialMap)&&!calibrated&&lootMode==0,"profile separation");
            LoadProfile(-1);
            Assert(profileIndex==1&&map.Equals(moved)&&SerializeProfile()==settings,"last saved profile restored");
            for(int h=720;h<=2160;h+=180){
                var area=new D.Rectangle(0,0,h*16/9,h);
                Assert(area.Contains(GameClock.Layout.Area(false,area.Width,h))&&area.Contains(GameClock.Layout.Area(true,area.Width,h)),"valid rectangle");
            }
            SelectResolution(new D.Size(2560,1440));Assert(profileIndex==0&&!calibrated,"resolution isolated");
            SelectResolution(new D.Size(1920,1080));Assert(profileIndex==1&&calibrated,"resolution restored");
            File.WriteAllLines(first,new[]{"1","","NaN "+settings.Substring(settings.IndexOf(' ')+1)});
            LoadProfile(-1);Assert(!calibrated&&map.Equals(initialMap),"reject corrupt profile");
        }finally{
            if(File.Exists(first))File.Delete(first);
            if(Directory.Exists(testFolder))Directory.Delete(testFolder);
            editExtra=0;editMoney=false;LoadProfile(0);resolution=oldResolution;profileFolder=savedFolder;
        }
    }
 }
}
