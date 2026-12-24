using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckMapLayout(){
        var player=new Coach();player.Init(false);player.CreateOverlay();
        player.Btn("MapLayoutBtn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var oldPath=player.mapSettingsPath;
        string temp=Path.Combine(Path.GetTempPath(),"Layout-"+Guid.NewGuid().ToString("N")+".txt");
        try{
            player.mapSettingsPath=temp;
            Assert(!player.ReadMapSettings("80 0 90 0 110 1 1 1 1")&&!player.ReadMapSettings("100 0 0"),"invalid layout rejected");
            Assert(player.ReadMapSettings("120 0 90 2 80 0 1 0 1")&&
                String.Join(" ",player.mapSettings)=="120 0 80 0 0 1"&&!player.CampTimersEnabled&&
                player.CompactMinimap,"legacy layout preserves remaining preferences");
            Assert(player.ReadMapSettings("120 0 80 1 0 1")&&player.mapSettings[RouteOption]==0,"no route on upgrade");
            player.CycleLayout(RouteOption);
            player.CycleLayout(1);
            Assert(File.ReadAllText(temp)=="v2 120 1 80 1 0 1"&&player.ReadMapSettings(File.ReadAllText(temp))&&
                player.mapSettings[1]==1&&player.layoutButtons.Length==6,"layout round trip");
            foreach(int height in new[]{720,1080,1440,2160}){
                var area=new D.Rectangle(-2200,38,height*16/9,height);
                for(int k=0;k<3;k++){
                    player.mapSettings[1]=k;
                    player.mapSettings[0]=120;
                    var adjusted=player.RegularLayout(area);
                    Assert(area.Contains(adjusted.Bounds)&&adjusted.Map==new OverlayLayout(area,initialMap).Map,
                        "card and native map bounds");
                }
            }
            player.mapSettings=(int[])layoutDefaults.Clone();
            player.ShowLayout();
            player.Shot("map-layout");
            Assert(player.Get<StackPanel>("MapLayoutPane").ActualHeight<=750,"layout panel fits");
            player.ClosePanel();
            Assert(jungle.Length==40,"all neutral camps");
            foreach(bool reverse in new[]{false,true}){
                Assert(NearestCamp(jungle[0].At(reverse),reverse)==0,"nearby camp in both orientations");
                Assert(NearestCamp(new Point(10,10),reverse)==-1,"no guess at a distance");
            }
            Assert(NearestCamp(new Point((jungle[2].Position.X+jungle[23].Position.X)/2,
                (jungle[2].Position.Y+jungle[23].Position.Y)/2),false)==-1,"no ambiguous camp");
            foreach(int i in new[]{0,4,29}){
                int s=jungle[i].Start;
                player.ToggleCamp(i,s-1);Assert(player.campDue[i]==0,"no early timers");
                player.ToggleCamp(i,s);Assert(player.campDue[i]==s+jungle[i].Cooldown,"record camp");
                player.ToggleCamp(i,s+2);Assert(player.campDue[i]==0,"cancel camp");
                player.ToggleCamp(i,s+4);
            }
            player.ResetMapLayoutMatch();Assert(player.campDue[0]==0,"new match clears camp");
            player.ToggleCamp(0,185);player.UpdateCampTimers(183);
            Assert(!player.CampCooling(0,185)&&player.campDue[0]==0,"rewind before clear invalidates camp record");
            player.ToggleCamp(0,190);player.UpdateCampTimers(275);
            Assert(player.campDue[0]==0,"expired camp cannot resurface after a clock correction");
            double now=player.Now;
            player.clock.Set(325,true,now);
            player.foreground=true;player.manualFlip=true;player.lane=1;player.tracking=false;
            player.latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);
            player.mapH=1080;player.lootHits=2;player.lootMe=HomeGuards[1];player.lootFlip=player.flipped;
            player.lootAt=player.goodTime=player.Now;
            var route=player.overlayRoute;
            Assert(player.RouteCamp(325)<0,"route opt in");player.mapSettings[RouteOption]=1;
            player.PaintOverlayRoute(325,true);
            Assert(player.RouteCamp(325)>=0&&route.Children.Count>0,"native farming route");
            player.showingRisk=true;player.PaintOverlayRoute(325,true);
            Assert(route.Children.Count==0,"risk suppresses routing");
            player.showingRisk=false;player.manualFlip=false;player.directionVotes=0;
            Assert(player.RouteCamp(325)<0,"no route without orientation");
            player.manualFlip=true;player.mapSettings[RouteOption]=0;
            Assert(player.RouteCamp(325)<0,"route setting respected");
            player.mapSettings[RouteOption]=1;
            var client=new D.Rectangle(0,0,1920,1080);
            var native=player.RegularLayout(client);
            int layers=player.overlayStage.Children.Count;
            player.tabHeld=true;
            player.PaintOverlayRoute(325,true);
            player.PositionOverlay(player.RegularLayout(client),1);
            Assert(player.MapSuspended&&!player.MapAligned&&player.RouteCamp(325)<0&&
                route.Children.Count==0&&player.overlayStage.Children.Count==layers&&
                player.overlayMap.Width==native.Map.Width&&player.overlayMap.Height==native.Map.Height,
                "Tab suspends recognition without changing native overlay dimensions");
            player.tabHeld=false;
            player.lootAt=player.Now-1;
            Assert(player.RouteCamp(325)<0,"stale player position suppresses routing");
            Console.WriteLine("Minimap settings, overlay route, Tab recognition lock and jungle timing passed");
        }finally{
            player.mapSettingsPath=oldPath;
            if(File.Exists(temp))File.Delete(temp);
            player.overlay.Close();player.win.Close();
        }
    }
 }
}
