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
            player.CycleLayout(1);
            Assert(player.ReadMapSettings(File.ReadAllText(temp))&&player.mapSettings[1]==1,"layout round trip");
            foreach(int height in new[]{720,1080,1440,2160}){
                var area=new D.Rectangle(-2200,38,height*16/9,height);
                for(int k=0;k<3;k++){
                    player.mapSettings[1]=player.mapSettings[3]=k;
                    player.mapSettings[0]=player.mapSettings[2]=120;
                    var adjusted=player.RegularLayout(area);
                    Assert(area.Contains(adjusted.Bounds)&&area.Contains(player.DetailBounds(area))&&
                        adjusted.Map==new OverlayLayout(area,initialMap).Map,"card, Tab and native map bounds");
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
            var client=new D.Rectangle(0,0,1920,1080);
            var snapshot=new MapShot{Map=new RenderTargetBitmap(424,424,96,96,PixelFormats.Pbgra32),Client=client,
                Generation=player.clock.Generation,Stamp=now,Side=1,Player=HomeGuards[1],Orientation=true,AllowRoute=true};
            player.lastShot=snapshot;
            Assert(player.FreshShot(client,now+.9,true)&&!player.FreshShot(client,now+1.2,true)&&
                player.FreshShot(client,now+4.9,false)&&!player.FreshShot(client,now+5.1,false),"Tab entry and expiry");
            Assert(!player.FreshShot(new D.Rectangle(0,0,1600,900),now,false),"resize invalidates prior frame");
            player.expandedMap=true;
            Assert(player.ShowTab(client,1)&&player.overlayMap.Visibility==Visibility.Collapsed,"separate Tab panel");
            player.ForgetShot();
            Assert(player.tabLayer==null&&player.lastShot==null,"release cached map");
            player.expandedMap=false;
            Assert(player.RouteCamp(snapshot,325,false)>=0,"lane farming route");
            snapshot.Warning="적 접근";Assert(player.RouteCamp(snapshot,325,false)<0,"risk suppresses farming");
            snapshot.Warning="";snapshot.Orientation=false;Assert(player.RouteCamp(snapshot,325,false)<0,"no route without orientation");
            Console.WriteLine("Minimap controls, isolated Tab snapshot, routing and jungle timing passed");
        }finally{
            player.mapSettingsPath=oldPath;
            if(File.Exists(temp))File.Delete(temp);
            player.overlay.Close();player.win.Close();
        }
    }
 }
}
