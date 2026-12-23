using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LaneCoach {
 partial class Coach {
    void CheckLiveBridgePins(){
        var c=new Coach();c.Init(false);
        try{
            c.CreateOverlay();c.SetOverlay(true);c.tracking=false;c.lane=1;
            var board=c.Get<Canvas>("Markers");
            Action<int,int> pins=(time,count)=>{
                c.DrawTarget(time);c.PaintOverlay(time,true);
                Assert(c.mapTargets.Length==count&&c.overlayPins.Children.Count==3*count&&
                    board.Children.Count==3*count,"both pin layers "+time+" count "+count);
            };
            var f=new ViewFrame();
            c.clock.Set(315,false,c.Now);
            c.latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);c.mapH=1080;
            foreach(bool flip in new[]{false,true}){
                c.flipped=flip;c.manualFlip=true;c.goodTime=c.Now;
                c.ClearLoot();c.currentDest="";c.manualPin=null;c.lane=1;
                double first=c.Now-.65;
                f.BridgeMask=3;c.ObserveLoot(f,first);pins(315,0);
                c.ObserveLoot(f,first+.12);pins(315,2);
                f.BridgeMask=2;c.ObserveLoot(f,first+.24);pins(315,1);
                Assert(c.mapTargets[0]==Bridges[1]&&c.BridgeTip.Contains("오른쪽"),"only right survives");
                c.lane=0;pins(315,0);c.lane=1;
                f.BridgeMask=0;c.ObserveLoot(f,first+.3);pins(315,0);
                f.BridgeMask=1;c.ObserveLoot(f,first+.37);pins(315,0);
                c.ObserveLoot(f,first+.42);pins(315,1);
                Assert(c.mapTargets[0]==Bridges[0],"left badge reappears at the same second");
                c.manualPin=new Point(191,210);c.currentDest="";
                f.BridgeMask=0;c.ObserveLoot(f,first+.5);pins(315,1);
                Assert(c.mapTargets[0]==c.manualPin.Value,"custom pin survives buff disappearance");
                c.manualPin=null;c.currentDest="";
                f.BridgeMask=3;c.ObserveLoot(f,first+.55);c.ObserveLoot(f,first+.6);
                pins(315,2);pins(910,0);pins(681,0);
                c.lootAt=c.Now-1;pins(315,0);
                c.tabHeld=true;pins(315,0);c.tabHeld=false;
            }
            c.flipped=false;c.lane=0;c.goodTime=c.Now;c.clock.Set(128,false,c.Now);
            bool present;
            c.campWatch[0].Observe(1,128,c.Now-.4,out present);
            c.campWatch[0].Observe(1,128,c.Now-.2,out present);pins(128,1);
            c.SetCamp(0,213,true);pins(128,0);
            Console.WriteLine("Bridge rings follow each visible side, stale readings and first camp cooldown passed");
        }finally{c.win.Close();}
    }
 }
}
