using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckTimerFrames(bool reverse){
        var p=new Coach{flipped=reverse,directionVotes=reverse?4:-4,foreground=true};
        p.latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);
        double epoch=p.Now-2;p.clock.Set(550,true,epoch);
        int tick=0;
        using(var image=new D.Bitmap(424,424)){
            for(int phase=0;phase<3;phase++){
                using(var g=D.Graphics.FromImage(image)){
                    g.Clear(D.Color.FromArgb(24,36,32));
                    g.FillPolygon(D.Brushes.Yellow,new[]{new D.Point(68,236),new D.Point(77,245),
                        new D.Point(68,254),new D.Point(59,245)});
                    foreach(int i in new[]{0,1,2,3,5,7,10,17,29,30,31})
                        if(phase!=1||i!=29)DrawCampSample(g,i,reverse,jungle[i].Tier);
                    if(phase!=1){
                        Point a=SoloPosition(0,reverse);
                        g.DrawRectangle(D.Pens.Silver,(int)a.X-3,(int)a.Y-3,6,6);
                        g.FillRectangle(D.Brushes.Silver,(int)a.X-1,(int)a.Y-1,2,2);
                    }
                }
                var frame=new ViewFrame{Alignment=1,Flip=reverse?1:0,Intel=WithSlotCorners(image,reverse),
                    Camps=ReadCampIcons(image,reverse),CampsFlipped=reverse};
                for(int n=0;n<4;n++){p.goodTime=p.Now;p.ObserveIntel(frame,epoch+tick++*.25);}
                if(phase==1)Assert(p.campDue[29]==871&&p.slotDue[0]==851&&p.slotWatch[0].Empty,
                    "icon pixels to simultaneous cooldowns");
                else Assert(p.campDue.All(t=>t==0)&&p.slotDue.All(t=>t==0)&&!p.slotWatch[0].Empty,
                    "icons initially present or respawned");
            }
        }
    }
    void CheckMinimapTimers(){
        foreach(bool reverse in new[]{false,true}){
            CheckTimerFrames(reverse);
            var p=new Coach();p.Init(false);p.CreateOverlay();
            try{
                p.foreground=true;p.flipped=reverse;p.directionVotes=reverse?4:-4;
                p.mapH=1080;p.latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);
                int side=reverse?1:0;
                double start=p.Now-5;p.clock.Set(650,true,start);
                var f=new ViewFrame{Intel=new MapEvidence(),Camps=new sbyte[jungle.Length],
                    CampsFlipped=reverse,Alignment=1,Flip=side};
                int tick=0;
                Action<int,int,int> read=(count,slot,camp)=>{
                    for(int n=0;n<count;n++){
                        p.goodTime=p.Now;
                        f.Intel.Present[side]=slot>0?1:0;
                        f.Intel.Empty[side]=slot<0?1:0;
                        f.Camps[0]=f.Camps[4]=f.Camps[29]=(sbyte)camp;
                        p.ObserveIntel(f,start+.25*tick++);
                    }
                };
                var map=p.Get<Canvas>("SlotSites");
                read(4,-1,-1);p.PaintSlots(map,651,true);
                Assert(map.Visibility==Visibility.Visible&&map.Children[0].Opacity==0&&p.campDue.All(x=>x==0)&&
                    p.slotDue[0]==0,"already gone at startup, no fabricated countdown");
                read(3,1,1);p.PaintSlots(map,651,true);
                Assert(map.Children[0].Opacity==1,"slot appears in both orientations");
                read(2,-1,-1);read(1,0,0);
                Assert(!p.slotWatch[0].Empty&&p.campDue[0]==0,"brief flicker is inconclusive");
                var a=SoloPosition(0,reverse);var b=jungle[0].At(reverse);
                f.Me=new D.PointF((float)a.X/424,(float)a.Y/424);
                f.Others=new[]{new D.PointF((float)b.X/424,(float)b.Y/424)};
                f.Alignment=0;f.Flip=-1;
                read(3,-1,-1);
                Assert(p.slotDue[0]==0&&p.campDue[0]==0,"player overlap never clears a site");
                f.Me=new D.PointF(-1,-1);f.Others=new D.PointF[0];
                p.showingRisk=true;read(4,-1,-1);p.showingRisk=false;
                Assert(p.campDue[0]==653+85&&p.campDue[4]==652+280&&p.campDue[29]==652+320,
                    "all three jungle durations use first clear frame, including during danger");
                Assert(p.slotDue[0]==653+300&&p.EstimatedSlot(0),"distant mixed site and final vault");
                p.PaintSlots(map,655,true);p.PaintSlots(p.overlaySlots,655,true);
                Assert(map.Children[0].Opacity==0&&p.overlaySlots.Children[0].Opacity==0,"no dim residual corners");
                p.PaintDashboardCamps(655);p.PaintCamps(655,true);
                Assert(p.Get<Canvas>("CampSites").Children.Count==6&&p.campLayer.Children.Count==6,
                    "dashboard and overlay timers without repeated guard votes");
                p.mapSettings[CompactOption]=1;p.PaintCamps(655,true);
                Assert(p.campLayer.Children.Count==2,"one concise timer");
                p.mapSettings[CompactOption]=0;
                p.ClearIntel();p.UpdateSlotTimers(655);p.UpdateCampTimers(655);
                Assert(p.campDue[0]>0&&p.EstimatedSlot(0),"focus change retains confirmed cooldowns");
                read(4,1,1);
                Assert(p.campDue.All(x=>x==0)&&p.slotDue[0]==0,"visible icons override stale estimates");
                p.ToggleCamp(0,655);p.SlotEdited(0);p.slotDue[0]=955;
                read(4,1,1);Assert(p.campDue[0]==740&&p.slotDue[0]==955,"manual overrides survive");
                p.MarkDashboardCamp(b);Assert(p.campDue[0]==0,"dashboard cancellation on correct side");
                p.ResetSlots();p.ResetMapLayoutMatch();read(3,1,1);p.ClearIntel();read(4,-1,-1);
                Assert(p.campDue.All(x=>x==0)&&p.slotDue.All(x=>x==0),"no estimated timing across Alt+Tab");
                p.ResetSlots();p.ResetMapLayoutMatch();read(3,1,1);read(4,-1,-1);
                int due=p.slotDue[0];Assert(due>0,"resumed tracking");
                p.UpdateSlotTimers(due+25);p.UpdateCampTimers(due+25);p.PaintSlots(map,due+25,true);
                Assert(map.Children[0].Opacity==0&&p.campDue.All(x=>x==0),"empty remains hidden past ETA");
                read(3,1,1);p.PaintSlots(map,661,true);
                Assert(map.Children[0].Opacity==1,"respawn restores corners");
                p.autoSlots=false;p.mapSettings[CampOption]=0;read(4,-1,-1);
                Assert(p.campDue.All(x=>x==0)&&p.slotDue.All(x=>x==0)&&p.slotWatch[0].Empty,
                    "automatic timers disabled independently from visibility");
                p.ResetSlots();p.ResetMapLayoutMatch();
                Assert(!p.slotWatch[0].Empty&&!p.campWatch[0].Empty,"new match clears hidden sites");
                p.mapSettings[CampOption]=1;p.mapSettings[CompactOption]=0;
                for(int i=0;i<jungle.Length;i++){
                    p.SetCamp(i,680,false);p.PaintCamps(660,true);
                    Assert(p.campLayer.Children.Count==2,"room for timer "+i+" flip="+reverse);
                    p.SetCamp(i,0,false);
                }
                if(!reverse){
                    p.Reset();p.clock.Set(659,false,p.Now);
                    p.SetCamp(2,677,true);p.SetCamp(12,738,true);p.SetCamp(30,902,true);
                    p.slotDue[0]=p.predictedSlot[0]=854;p.mapSettings[CampOption]=1;
                    p.Render(true);p.Shot("minimap-timers");
                }
            }finally{p.overlay.Close();p.win.Close();}
        }
        Console.WriteLine("Slot visibility, jungle timers, occlusion, Alt+Tab, respawn and manual overrides passed");
    }
 }
}
