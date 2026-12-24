using System;
using System.Windows;

namespace LaneCoach {
 partial class Coach {
    // Manual records override estimates from the visible minimap.
    const int SlotCooldown=300;
    readonly int[] slotDue=new int[slotSites.Length];
    int nextSlot=-1,nearSlot=-1,nearHits;
    bool hotSlot,slotKeyRequested;
    double nearStamp=-100,feedbackUntil=-100,lastSlotKey=-100;
    string slotFeedback="",slotNotice="";
    bool SlotsEnabled{get{return !hidePins&&slotDisplay!=SlotDisplay.Off;}}
    void ResetSlots(){
        Array.Clear(slotDue,0,slotDue.Length);
        Array.Clear(editedSlotUntil,0,editedSlotUntil.Length);
        Array.Clear(predictedSlot,0,predictedSlot.Length);
        foreach(var watch in slotWatch)watch.Reset();
        nearStamp=feedbackUntil=lastSlotKey=-100;nextSlot=nearSlot=-1;
        nearHits=0;slotFeedback=slotNotice="";
    }
    void SlotHotkey(bool enabled){
        if(enabled==slotKeyRequested)return;
        slotKeyRequested=enabled;
        if(!enabled){
            if(hotSlot)GameClock.UnregisterHotKey(hwnd,85);
            hotSlot=false;nearHits=0;return;
        }
        hotSlot=GameClock.RegisterHotKey(hwnd,85,0x4002,0x75);
        if(!hotSlot)SlotFeedback("Ctrl+F6 사용 중 · 영역 조절에서 Shift+클릭");
    }
    void ObserveSlotPosition(System.Drawing.PointF me,double stamp){
        var player=new Point(me.X*424,me.Y*424);
        if(flipped)player=slotTurn.Transform(player);
        int index=-1;
        double closest=double.MaxValue,second=double.MaxValue;
        for(int i=0;i<slotSites.Length;i++){
            double d=(player-slotSites[i].Center).Length;
            if(d<closest){second=closest;closest=d;index=i;}
            else if(d<second)second=d;
        }
        if(closest>14||second-closest<4)index=-1;
        if(nearSlot!=index||stamp-nearStamp>.8||index<0)nearHits=0;
        nearSlot=index;nearStamp=stamp;
        if(index>=0)nearHits++;
    }
    void SlotFeedback(string text){
        slotFeedback=text;feedbackUntil=Now+3.5;
    }
    void MarkNearbySlot(){
        System.Drawing.Rectangle client;
        if(!GameClock.ActiveClient(out client)||!ClockReady||!SlotsEnabled||Now-lastSlotKey<.65)return;
        lastSlotKey=Now;
        if(!MapLive||client!=lastClient||nearSlot<0||nearHits<2||Now-nearStamp>.8||
           (!manualFlip&&(flipped?directionVotes<2:directionVotes> -2))){
            SlotFeedback("위치 불확실 · 영역 조절에서 Shift+클릭");return;
        }
        ToggleSlot(nearSlot);
    }
    void ToggleSlot(int index){
        int s=clock.Time(Now);
        if(!SlotsEnabled||Respawning||LowHealth||MapSuspended||showingRisk||returning>=0)return;
        bool undo=(clock.Manual||clock.Synced)&&slotDue[index]>s;
        bool frozen=!ClockReady&&!foreground&&Now-awayAt<=5&&clock.FreshAt(awayAt);
        if(!undo&&!ClockReady&&!frozen){
            SlotFeedback("경기 시계를 먼저 연결하세요");return;
        }
        if(!undo&&s<480){SlotFeedback("슬롯머신은 08:00부터 기록해요");return;}
        SlotEdited(index);slotDue[index]=undo?0:s+SlotCooldown;
        SlotFeedback(undo?slotSites[index].Name+" · 기록 취소":
            (frozen?"전환 시각 "+Stamp(s):slotSites[index].Name)+" · "+Stamp(slotDue[index])+" 재확인");
        PaintHud(s);
    }
    void UpdateSlotTimers(int s){
        nextSlot=-1;
        string ready="";
        bool timed=clock.Manual||clock.Synced;
        for(int i=0;i<slotDue.Length&&timed;i++){
            if(slotDue[i]==0)continue;
            int left=slotDue[i]-s;
            if(left<=-6||left>SlotCooldown+2||s<480){
                if(left>SlotCooldown+2||s<480)slotWatch[i].Reset();
                slotDue[i]=predictedSlot[i]=0;continue;
            }
            if(left<=0){ready=slotSites[i].Name+" · 슬롯머신 재확인";continue;}
            if(nextSlot<0||slotDue[i]<slotDue[nextSlot])nextSlot=i;
        }
        slotNotice=Now<feedbackUntil?slotFeedback:ready;
        var status=Txt("SlotStatus");
        string countdown=nextSlot<0?"":(EstimatedSlot(nextSlot)?"추정 ":"")+slotSites[nextSlot].Name+" · "+Stamp(slotDue[nextSlot]-s)+" 후";
        status.Text=QuietMap||LowHealth||MapSuspended||!SlotsEnabled||showingRisk||returning>=0?"":slotNotice!=""?slotNotice:countdown;
        if(mini&&status.Text!=""&&!showingRisk&&returning<0){
            if(slotNotice!="")Txt("SmTip").Text=slotNotice;
            else if(!rift.Near(s)&&currentGoal>=0&&slotDue[nextSlot]<Playbook.Goals[currentGoal].Time)
                Txt("SmNext").Text="슬롯 · "+countdown;
        }
    }
 }
}
