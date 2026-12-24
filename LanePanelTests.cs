using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LaneCoach {
 partial class Coach {
    void CheckLanePanel(){
        var c=new Coach();c.Init(false);c.CreateOverlay();c.SetOverlay(true);
        var pos=new OverlayLayout(new System.Drawing.Rectangle(0,0,1920,1080),initialMap);
        try{
            c.Render(true);c.Shot("lane-empty");
            Assert(c.Get<Viewbox>("MapZoom")==null&&c.lanePlan.Target==0,"no live or sample map");
            Assert(c.Get<StackPanel>("LaneBoard").ActualHeight<=660,"lane analysis fits");
            c.AcceptHero(13,c.Now-.5);c.AcceptHero(13,c.Now);c.Render(true);
            Assert(c.LaneId(0)==13&&c.lanePicks[0]==0,"auto self");
            c.OpenLanePick(2);c.Shot("lane-picker");
            Assert(c.laneRoster.Children.Count==44&&c.Get<Border>("ModalCard").ActualHeight<890,"roster fits");
            c.laneSearch.Text="ㅎㅇㅈ";
            var haze=c.laneRoster.Children.Cast<Button>().Single(b=>b.Visibility==Visibility.Visible);
            Assert(!haze.IsEnabled,"already on our team");
            c.SelectLaneHero(13);Assert(c.LaneId(2)==0,"no duplicate");
            c.laneSearch.Text="Abrams";
            c.laneRoster.Children.Cast<Button>().Single(b=>b.Visibility==Visibility.Visible).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(c.pickIndex==3&&c.lanePlan.Target==6&&c.lanePlan.Caution.Contains("에이브럼스"),"single opponent");
            c.SelectLaneHero(87);c.SelectLaneHero(15);
            Assert(!c.Blocking&&c.LaneId(1)==15&&c.lanePlan.Target==87&&c.laneLines[1].Text.Contains("헤이즈"),"2v2 completed");
            c.clock.Set(80,true,c.Now);c.Render(true);c.Shot("lane-matchup");
            c.PreviewOverlay();c.Shot("lane-preview");
            Assert(c.Txt("LanePreviewText").Text==c.laneBook.Get(87).Weakness,"matchup preview");
            c.ClosePanel();
            Assert(!c.ShowLaneNotice(480)&&c.ShowLaneNotice(479),"lane time window");
            for(int i=0;i<4;i++){
                c.PositionOverlay(pos,1,72+9*i);
                Assert(c.laneStrip.Visibility==Visibility.Visible&&!c.laneStripText.Text.Contains("743477")&&
                    Canvas.GetTop(c.laneStrip)+c.laneStrip.Height<Canvas.GetTop(c.liveCard)&&
                    Canvas.GetTop(c.liveCard)+c.liveCard.Height<Canvas.GetTop(c.overlayMap),"matchup strip placement");
                if(i==0)Assert(c.laneStripText.Text==c.laneBook.Get(87).Weakness,"priority opening");
                if(i==1)Assert(c.laneStripText.Text==c.lanePlan.Engage,"combo");
                if(i==2)Assert(c.laneStripText.Text==c.laneBook.Get(6).Weakness,"second enemy");
                if(i==3)Assert(c.laneStripText.Text==c.lanePlan.Caution,"warning");
            }
            c.PositionOverlay(pos,1,80);c.PaintOverlay(80,false);
            ImageSource underlay=null;
            if(File.Exists("latest38731.png")){
                using(var raw=new System.Drawing.Bitmap("latest38731.png"))
                    underlay=ViewFrame.Crop(ViewFrame.From(raw),new Region(.05,.064,.39,.39),1440);
            }
            c.OverlayShot("lane-overlay",underlay);
            c.showingRisk=true;Assert(!c.ShowLaneNotice(70),"risk");c.showingRisk=false;
            c.entered.Health=35;Assert(!c.ShowLaneNotice(70),"health");c.entered.Health=-1;
            c.clock.Set(70,false,c.Now);Assert(!c.ShowLaneNotice(70),"clock paused");
            c.clock.Set(70,true,c.Now);
            c.tabHeld=true;Assert(!c.ShowLaneNotice(70),"tab");c.tabHeld=false;
            c.returning=0;Assert(!c.ShowLaneNotice(70),"return");c.returning=-1;
            c.clock.Set(158,true,c.Now);
            c.foreground=true;c.lootHits=2;c.lootMe=new Point(214,268);c.directionVotes=-3;
            c.mapH=1080;c.latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);
            c.tracking=false;c.Render(true);
            Assert(c.mapTargets.Length==0,"no false guardian pin at snack time");
            c.PeekSnack();c.lootAt=c.goodTime=c.Now;c.Render(true);
            c.PositionOverlay(pos,1,158);c.PaintOverlay(158,true);
            Assert(c.overlayPins.Children.Count==0&&c.overlayLoot.Children.Count==1&&
                c.laneStrip.Visibility==Visibility.Collapsed&&((TextBlock)c.liveCard.FindName("Action")).Text.Contains("57m"),"focus overlay");
            if(underlay!=null){
                using(var raw=new System.Drawing.Bitmap("latest38731.png"))
                using(var sub=raw.Clone(new System.Drawing.Rectangle(72,92,562,562),System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
                    c.flipped=c.lootFlip=Movement.YellowSide(sub)==1;c.directionVotes=c.flipped?3:-3;
                    var me=Player.Locate(sub);
                    c.lootMe=new Point(me.X*424,me.Y*424);
                    c.PeekSnack();c.lootAt=c.goodTime=c.Now;c.PaintOverlay(158,true);
                }
            }
            c.OverlayShot("snack-focus",underlay);
            c.Btn("Tune").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(c.Get<Viewbox>("PinEditor").Visibility==Visibility.Visible,"preview pin editor");
            c.Btn("EditCash").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(c.Get<Viewbox>("PinEditor").Visibility==Visibility.Collapsed,"editor hidden for cash");
            c.ClosePanel();
            c.foreground=false;c.RefreshHeroBadge(c.Now+25);c.PaintLanePanel(158);
            Assert(c.LaneId(0)==13&&c.CurrentHero==null&&c.LaneId(3)==87,"remember lane through focus loss");
            c.AcceptHero(6,c.Now-.5);c.AcceptHero(6,c.Now);c.PaintLanePanel(158);
            Assert(c.lanePlan==null&&!c.ShowLaneNotice(158),"auto conflict suppresses advice");
            c.OpenLanePick(0);c.SelectLaneHero(13);
            Assert(c.LaneId(0)==13&&c.lanePlan.Target==87,"manual correction");
            c.Reset();Assert(c.LaneId(0)==0&&c.lanePlan.Target==0&&c.lanePicks.All(x=>x==0),"new match");
            c.SetCounterEnemies(new[]{15,6,87});Assert(!c.CanImportLane(),"never infer two laners from a team");
            c.SetCounterEnemies(new[]{15,6});c.PaintLanePanel(0);
            c.Btn("LaneImport").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(c.LaneId(2)==15&&c.LaneId(3)==6&&!c.CanImportLane(),"explicit import");
            c.Btn("LaneClear").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(c.LaneId(2)==0&&c.counterEnemies.Count==2,"independent of counter editor");
            Console.WriteLine("Lane selection, matchup, native overlay, snack focus, priority and resets passed");
        }finally{c.overlay.Close();c.win.Close();}
    }
 }
}
