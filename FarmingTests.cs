using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckMapBuffers(){
        // Force overlapping leases without depending on thread-pool scheduling.
        using(var a=MapBuffers.Rent())
        using(var b=MapBuffers.Rent()){
            Assert(a.Pixels(64)!=b.Pixels(64)&&a.Mask(64)!=b.Mask(64)&&
                   a.Indices(64)!=b.Indices(64)&&a.Columns!=b.Columns&&a.Dots!=b.Dots,
                   "overlapping map reads have independent scratch space");
        }
        using(var large=new D.Bitmap(842,842))
        using(var map=new D.Bitmap(420,420)){
            using(var g=D.Graphics.FromImage(large))g.Clear(D.Color.Black);
            using(var g=D.Graphics.FromImage(map))g.Clear(D.Color.Black);
            for(int y=-13;y<=13;y++)for(int x=-13;x<=13;x++){
                int r=x*x+y*y;
                if(r>=25&&r<=49)map.SetPixel(260+x,250+y,D.Color.Lime);
                if(r>=81&&r<=169)map.SetPixel(150+x,150+y,D.Color.FromArgb(252,60,12));
                if(r<64&&x>=0)map.SetPixel(150+x,150+y,D.Color.White);
            }
            var missing=new D.PointF(-1,-1);
            Assert(Player.Locate(large)==missing,"blank high-resolution map");
            var me=Player.Locate(map);
            var others=Visitors.Find(map);
            Assert(me.X>.60&&me.Y>.57&&others.Length==1,"smaller map after buffer growth");
            var first=others[0];
            var evidence=MapIntelReader.Read(map);
            Assert(MapGuard.Inspect(large)==0&&Waves.Find(large)==0&&Visitors.Find(large).Length==0,
                   "no previous markers in blank map");
            var blank=MapIntelReader.Read(large);
            Assert(others[0]==first&&first.X>.33&&first.X<.38&&
                   evidence.Present!=blank.Present&&evidence.Empty!=blank.Empty,
                   "returned frame arrays survive scratch reuse");
            using(var g=D.Graphics.FromImage(map))g.FillRectangle(D.Brushes.Lime,0,0,100,140);
            Assert(Player.Locate(map)==missing,"candidate limit uses current size, not capacity");
        }
    }

    void CheckFarming(){
        var jungle=new D.PointF(.35f,.57f);
        var middle=new D.PointF(.5f,.57f);
        var unknown=new D.PointF(-1,-1);
        var data=new LaneReturn();
        for(int i=0;i<4;i++)data.Step(jungle,7,-1,i*.25);
        Assert(data.Alert(.75)<0,"no inferred home from jungle");
        for(int i=0;i<4;i++)data.Step(middle,7,-1,1+i*.25);
        Assert(data.Alert(1.75)<0,"no return while already there");
        for(int i=0;i<4;i++)data.Step(jungle,5,-1,2+i*.25);
        Assert(data.Alert(2.75)<0,"ignore unrelated lane");
        data.Step(jungle,2,-1,3);data.Step(jungle,2,-1,3.25);
        Assert(data.Alert(3.25)<0,"short wave ignored");
        data.Step(unknown,2,-1,3.4);data.Step(jungle,2,-1,3.5);
        Assert(data.Alert(3.5)<0,"missing player breaks streak");
        data.Step(jungle,2,-1,3.75);data.Step(jungle,2,-1,4);
        Assert(data.Alert(4)==1,"return to last stable lane");
        data.Step(middle,2,-1,4.25);
        Assert(data.Alert(4.25)<0,"return clears alert");
        for(int i=0;i<4;i++)data.Step(jungle,2,-1,4.5+i*.25);
        Assert(data.Alert(5.25)<0,"suppress repeated warning");
        for(int i=0;i<4;i++)data.Step(jungle,1,0,6+i*.25);
        Assert(data.Alert(6.75)==0&&data.Alert(8)<0,"manual lane, stale sample");
        for(int i=0;i<4;i++)data.Step(new D.PointF(.5f,.87f),4,2,8+i*.25);
        Assert(data.Alert(8.75)<0,"do not send players out from base");

        Reset();SetOverlay(true);
        Action<int> at=s=>{clock.Set(s,false,Now);Render(true);PaintOverlay(s,true);};
        tracking=false;lane=1;
        at(119);
        Assert(mapTargets.Single()==Crossings[1]&&Txt("MainTip").Text.Contains("스킬"),"stay for the wave before 02:00");
        at(120);
        Assert(mapTargets.Single()==Camps[1]&&Txt("MainTip").Text.Contains("캠프"),"camp only after spawn");
        at(180);
        Assert(mapTargets.Single()==new Point(214,244)&&Txt("Situation").Text.Contains("상자")&&
            Txt("MainTip").Text.Contains("상자")&&Txt("Destination").Text.Contains("상자"),"same 03:00 task and friendly guardian");
        at(240);
        Assert(mapTargets.Length==2&&Txt("Destination").Text.Contains("옆 라인"),"lane support follows local farm");
        foreach(int t in new[]{800,1080}){
            at(t);
            Assert(mapTargets.Length==0&&overlayPins.Children.Count==0,"no invented enemy structures");
        }
        tracking=true;Reset();
        at(479);ToggleSlot(0);Assert(slotDue.All(v=>v==0),"no clears before spawn");
        at(527);manualPin=new Point(120,240);currentDest="";ToggleSlot(0);
        Assert(slotDue[0]==827&&manualPin.HasValue,"08:47 to 13:47, keep custom pin");
        var layer=Get<Canvas>("SlotSites");
        Assert(layer.Children[0].Opacity==0&&layer.Children[1].Opacity==1,"hide only recorded site");
        ToggleSlot(1);ToggleSlot(1);Assert(slotDue[1]==0&&slotDue[0]==827,"cancel a single site");
        at(551);ToggleSlot(2);feedbackUntil=-100;at(551);
        Assert(nextSlot==0&&slotDue[2]==851&&Txt("SlotStatus").Text.Contains("04:36"),"two independent camp timers");
        var bell=slotSites[0].Center;
        var pos=new D.PointF((float)bell.X/424,(float)bell.Y/424);
        ObserveSlotPosition(pos,1);ObserveSlotPosition(pos,1.3);
        Assert(nearSlot==0&&nearHits==2,"stable nearest site");
        var a=slotSites[9].Center;var b=slotSites[10].Center;
        ObserveSlotPosition(new D.PointF((float)a.X/424,(float)(a.Y+b.Y)/848),1.6);
        Assert(nearSlot<0,"uncertain plaza position");
        flipped=true;pos=new D.PointF((float)(2*SlotCenterX-bell.X)/424,1-pos.Y);
        ObserveSlotPosition(pos,2);ObserveSlotPosition(pos,2.3);at(551);
        Assert(nearSlot==0&&slotDue[0]==827&&overlaySlots.Children[0].Opacity==0,"clock and camp rotate together");
        flipped=false;manualPin=null;currentDest="";
        at(826);Assert(nextSlot==0&&Txt("SlotStatus").Text.Contains("00:01"),"game clock countdown");
        Assert(((TextBlock)liveCard.FindName("Left")).Text.Contains("00:01"),"next slot in overlay");
        OverlayShot("slots-timer",diagram);
        at(827);Assert(nextSlot==2&&slotNotice.Contains("재확인")&&layer.Children[0].Opacity==1,"due and following site");
        OverlayShot("slots-ready",diagram);
        at(833);Assert(slotDue[0]==0&&slotDue[2]==851&&slotNotice=="","expire notice");
        at(490);Assert(slotDue.All(v=>v==0),"rewind removes impossible records");
        ToggleSlot(3);Reset();Assert(slotDue.All(v=>v==0),"clear on new match");
        clock.Observe(526,Now-1.6,true);clock.Observe(527,Now-.6,true);
        awayAt=Now;clock.SetFocused(false,awayAt);ToggleSlot(2);
        Assert(slotDue[2]==clock.Time(Now)+300&&slotNotice.Contains("전환 시각"),"recent frozen anchor");
        awayAt=Now-8;ToggleSlot(4);Assert(slotDue[4]==0,"no stale alt-tab record");
        Reset();

        tracking=false;lane=2;clock.Set(532,true,Now);
        latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);mapH=1080;goodTime=Now;
        ToggleSlot(0);
        for(int i=0;i<3;i++)See(new ViewFrame{Me=jungle,WaveMask=4},Now-.5+i*.25);
        Render(true);PaintOverlay(532,true);
        var action=(TextBlock)liveCard.FindName("Action");
        Assert(returning==2&&action.Text.Contains("오른쪽 복귀")&&overlayPins.Children.Count==0&&
            overlaySlots.Visibility==Visibility.Collapsed&&Txt("SlotStatus").Text=="","return over farming");
        entered.Health=35;PaintHud(532);PaintOverlay(532,true);
        Assert(returning<0&&action.Text.Contains("회복")&&Txt("MainTip").Text.Contains("회복")&&
            Txt("WarningTitle").Text.Contains("체력")&&mapTargets.Length==0,"low health overrides return");
        entered.Health=36;PaintHud(532);PaintOverlay(532,true);
        Assert(returning==2&&action.Text.Contains("오른쪽 복귀")&&Txt("MainTip").Text==Playbook.Now(532).Title&&
            Txt("Detail").Text==Playbook.Now(532).Detail,"restore live return and card in same second");
        entered.Health=-1;
        OverlayShot("return-warning",diagram);
        PaintOverlay(532,false);Assert(!action.Text.Contains("복귀 확인"),"no stale overlay warning");
        ToggleSlot(1);Assert(slotDue[1]==0,"do not record unseen during warning");
        mini=true;Render(true);Assert(Txt("SmTip").Text.Contains("복귀"),"mini warning");mini=false;
        movement.AlertUntil=Now+4;movement.Message="왼쪽에서 적 접근 추정 · 뒤로 빠지고 핑";
        Render(true);PaintOverlay(532,true);
        Assert(action.Text.Contains("후퇴")&&returning<0,"player danger first");
        movement.AlertUntil=-100;Render(true);
        Btn("ReturnToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(returning<0&&!returnOn&&Get<Border>("Warning").Visibility==Visibility.Collapsed,"turn off return notices");
        Btn("ReturnToggle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Reset();lane=1;tracking=true;SetOverlay(System.Windows.Forms.Screen.AllScreens.Length==1);
        Console.WriteLine("Lane return, alert priority, camp timers and cancellation passed");
    }
 }
}
