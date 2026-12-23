using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckGuide(){
        CheckAutoEvents();CheckMapIntel();CheckSlotIcons();CheckCampIcons();CheckMinimapTimers();CheckShopIntel();
        CheckCombatSignals();CheckQuickControls();
        Reset();SetOverlay(false);ChooseShop(ShopMode.Manual);
        Console.WriteLine("v1.5 forecasts, combat smoothing, respawn card, sharing, display modes and settings passed");
    }
    void CheckCombatSignals(){
        int floor=SoulForecast.Seconds(600,400,800,1.75);
        int limit=SoulForecast.Seconds(600,400,800,1);
        Assert(floor>0&&floor<limit&&limit<SoulForecast.Seconds(600,600,800,1),"safe before complete");
        Assert(SoulForecast.Seconds(600,700,800,1)<0&&SoulForecast.Estimate(0,0,100)=="","invalid conversions");
        Assert(SoulForecast.Seconds(600,400,300,1)>limit&&SoulForecast.Seconds(600,400,1500,1)<limit,"conversion minute scaling");
        var h=new CombatWatch();
        h.Health(95,1);h.Health(94,1.5);Assert(!h.Active(1.6),"small change");
        h.Health(84,2);Assert(h.Active(2.5)&&!h.Active(6),"sharp drop limited warning");
        h.Health(30,9);Assert(!h.Active(9.2),"stale health");
        Assert(CombatReader.Meaning("회복량 감소 30%").Contains("회복")&&
            CombatReader.Meaning("SILENCED").Contains("침묵")&&CombatReader.Meaning("45 / 48")=="","status labels");
        var c=new CombatText{Effect=CombatReader.Meaning("HEALING REDUCED")};
        c.Times[4]=22;h.Observe(c,100,1);Assert(h.Effect(1.1)==""&&h.Timer(100,1.1)=="","single text frame");
        c.Times[4]=21;h.Observe(c,101,2);Assert(h.Effect(2.1).Contains("감소")&&h.Timer(101,2.1)=="","confirm status");
        c.Times[4]=20;h.Observe(c,102,3);Assert(h.Timer(102,3.1).Contains("5번")&&h.Timer(102,5)=="","item timer and expiration");
        c.Times[4]=50;h.Observe(c,103,4);Assert(h.Timer(103,4)=="","reset on number jump");
        var reload=h.Reload;
        reload.Push(.9,5);reload.Push(.82,5.15);Assert(reload.Left(5.2)<0,"ring warmup");
        reload.Push(.74,5.3);Assert(reload.Left(5.31)>1&&reload.Left(5.9)<0,"decreasing arc");
        reload.Push(.85,5.45);Assert(reload.Left(5.46)<0,"direction reversal");
        reload.Push(-1,6);reload.Push(.2,6.1);reload.Push(.3,6.25);reload.Push(.4,6.4);
        Assert(Math.Abs(reload.Left(6.4)-.9)<.01,"increasing arc");
        using(var ring=new D.Bitmap(120,120)){
            using(var g=D.Graphics.FromImage(ring))
            using(var p=new D.Pen(D.Color.OrangeRed,4)){
                g.DrawArc(p,12,12,96,96,-90,-180);
                Assert(ReloadMeter.Fraction(ring)<0,"wrong reticle");
                for(int i=-1;i<=1;i++)g.FillRectangle(D.Brushes.OrangeRed,59+i*4,55,3,10);
                double fraction=ReloadMeter.Fraction(ring);
                Assert(fraction>.45&&fraction<.57,"half ring glyph");
            }
        }
        if(Environment.GetEnvironmentVariable("COACH_OCR_TESTS")=="1")CheckCombatOcr();
        int count=0;
        foreach(string name in new[]{"3860245950","3860253921","3860275398","3860275900","3860308969","3860313141","3860331472","3860335744","slots-1080","slots-1440"}){
            string file=name.StartsWith("slots")?name+".jpg":Path.Combine("eventtest",name+".jpg");
            if(!File.Exists(file))continue;
            using(var img=new D.Bitmap(file)){
                int r=(int)Math.Round(img.Height/18.0);
                using(var zone=img.Clone(new D.Rectangle(img.Width/2-r,img.Height/2-r,r*2,r*2),D.Imaging.PixelFormat.Format32bppRgb)){
                    bool visible=name=="3860275398"||name=="3860335744";
                    Assert((ReloadMeter.Fraction(zone)>0)==visible,"public reload reticle "+name);
                    count++;
                }
            }
        }
        Console.WriteLine("Reload ring optional HUD samples passed: "+count);
    }
    void CheckCombatOcr(){
        var reader=new CombatReader();
        using(var text=new D.Bitmap(680,240))
        using(var g=D.Graphics.FromImage(text))
        using(var font=new D.Font("Arial",36,D.FontStyle.Bold,D.GraphicsUnit.Pixel)){
            g.Clear(D.Color.Black);
            g.DrawString("HEALING REDUCED",font,D.Brushes.White,100,140);
            Assert(reader.Status(text).Contains("회복"),"Windows OCR effect");
        }
        foreach(bool investment in new[]{false,true}){
            using(var inv=new D.Bitmap(551,146)){
                using(var g=D.Graphics.FromImage(inv))
                using(var font=new D.Font("Arial",21,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
                using(var align=new D.StringFormat{LineAlignment=D.StringAlignment.Center,Alignment=D.StringAlignment.Center}){
                    g.Clear(D.Color.Black);
                    g.DrawString("18",font,D.Brushes.White,investment?136:53,investment?104:101,align);
                    g.DrawString("32",font,D.Brushes.White,investment?414:363,investment?48:39,align);
                }
                var times=new int[12];
                reader.Timers(inv,1080,investment,times);
                Assert(times[0]==18&&times[11]==32&&times.Skip(1).Take(10).All(x=>x==0),
                    "Windows OCR inventory "+investment+" "+String.Join(",",times));
            }
        }
        Console.WriteLine("Windows OCR effect and inventory slot crops passed");
    }
    void CheckQuickControls(){
        bool focused=foreground;
        Reset();SetOverlay(true);
        string prefs=String.Join(" ",PreferenceValues());
        Assert(!ReadPreferences(prefs+" 1")&&!ReadPreferences("bad")&&ReadPreferences(prefs),"settings limits");
        Assert(TeamLine(500)=="","no team message before clock");
        clock.Set(889,true,Now);manualPrice=2400;ChooseShop(ShopMode.Manual);
        manualCash=true;balance=2600;entered.Unsecured=600;entered.Health=78;Render(true);
        Assert(Forecast(889).Contains("목표액")&&Txt("Buy").Text.Contains("400"),"at risk projection");
        foreground=true;ApplyEvents(new EventSample{Boost=111,Boss=306,Crystal=151},888,Now-.8);
        ApplyEvents(new EventSample{Boost=110,Boss=305,Crystal=150},889,Now);
        Render(true);
        Assert(TeamLine(889).Contains("15:00")&&TeamLine(889).Contains("보스")&&
            Txt("Event3").Text.Contains("자동")&&!Txt("Event3").Text.Contains("회"),"share objective times, no false counts");
        OpenGuide();
        for(int i=0;i<preferenceNames.Length;i++){
            int old=PreferenceValues()[i];
            SwitchPreference(i);Assert(PreferenceValues()[i]!=old,"preference "+i);
            Assert(ReadPreferences(prefs),"restore switches");
        }
        ApplyEvents(new EventSample{Boost=111,Boss=306,Crystal=151},888,Now-.8);
        ApplyEvents(new EventSample{Boost=110,Boss=305,Crystal=150},889,Now);
        SyncPreferenceLabels();OpenGuide();Shot("guide-options");
        Assert(Get<StackPanel>("GuidePane").ActualHeight<810,"settings fit");
        OpenTools();Shot("auto-events");ClosePanel();
        reminder=1;
        for(int s=1;s<=21;s++)Remind(s,true,s);
        Assert(reminding,"map reminder");Remind(22,false,22);
        Assert(!reminding,"reminder suppressed");
        var f=new ViewFrame{Client=new D.Rectangle(D.Point.Empty,resolution),Alignment=0,AlternateAlignment=1,AlternateChecked=true};
        otherMap=initialMap;profilePinned=false;
        Assert(!BetterLayout(f)&&!BetterLayout(f)&&BetterLayout(f),"alternate must repeatedly match");
        f.Alignment=1;Assert(!BetterLayout(f),"same screen tie");
        profilePinned=true;f.Alignment=-1;Assert(!BetterLayout(f),"manual preference");
        otherMap=null;
        tracking=false;lane=2;autoEvents=false;ClearAutoEvents();
        ApplyEvents(new EventSample{Death=19},888,Now-.8);
        ApplyEvents(new EventSample{Death=18},889,Now);
        Render(true);PaintOverlay(889,true);
        Assert(Respawning&&((TextBlock)liveCard.FindName("Action")).Text.Contains("부활")&&
           overlaySlots.Visibility==Visibility.Collapsed&&overlayPins.Children.Count==0,"death card hides farming");
        Assert(Health<0&&AtRisk<0&&Forecast(889)==""&&Shortfall==0&&!Txt("Buy").Text.Contains("사망 시")&&
            Txt("WarningDetail").Text.Contains("오른쪽"),"no stale health or risk while respawning");
        OverlayShot("respawn-card",diagram);Shot("respawn-coaching");
        foreground=false;ClearGuidance();Assert(!Respawning,"lost focus");
        tracking=true;lane=1;autoEvents=true;SetOverlay(false);showTunnels=true;Render(true);Shot("tunnels-bridge");
        Assert(Get<Canvas>("IntelSites").Children.Count>=19,"tunnel preview");
        showTunnels=false;foreground=true;combatWatch.Health(90,Now-.5);combatWatch.Health(80,Now);
        Render(true);PaintOverlay(889,true);
        Assert(InCombat&&overlaySlots.Visibility==Visibility.Collapsed&&Txt("Situation").Text.Contains("체력"),"combat blocks farm");
        foreground=focused;ClearGuidance();ReadPreferences(prefs);manualPrice=800;Reset();
        Assert(Forecast(0)==""&&TeamLine(0)==""&&IntelStatus=="","cleared match");
    }
 }
}
