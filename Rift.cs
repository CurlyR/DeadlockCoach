using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 // Match-clock seconds only. A visual appears first; the global title follows
 // 60s later. The capture zone is expected to open 20s after that title.
 sealed class RiftClock {
    const int Delay=20,FirstNotice=660;
    int notice=-1,first=-1;
    double firstRead=-100;
    public int Open {get{return notice<0?-1:notice+Delay;}}
    public int Earliest {get{return Open<0?FirstNotice+Delay:Open+360;}}
    public int Latest {get{return Earliest+120;}}
    public void ClearCandidate(){first=-1;firstRead=-100;}
    public void Reset(){notice=-1;ClearCandidate();}
    public void Sync(int s){notice=s;ClearCandidate();}
    public bool Reading(bool? found,int s,double when){
        if(found!=true||s<650||notice>=0&&s-notice<300){ClearCandidate();return false;}
        if(first<0||s<first||s-first>2||when-firstRead>1.8){
            first=s;firstRead=when;return false;
        }
        Sync(first);return true;
    }
    public bool Near(int s){return notice>=0&&s>=notice&&s<=Open+15;}
    public bool Window(int s){return s>=Earliest-50&&s<=Latest;}
    public string Range {get{return Playbook.Stamp(Earliest)+"~"+Playbook.Stamp(Latest);}}
    public string Label(int s){
        if(Near(s))return s<Open?"균열 약 "+(Open-s)+"초 후  ·  "+Playbook.Stamp(Open):"균열 개방 예상  ·  다리 확인";
        if(s>Latest)return "균열 공지 대기  ·  약 6~8분 주기";
        return (Open<0?"첫 균열 ":"다음 균열 ")+Range+" 예상";
    }
    public bool Inline(int s,int next){
        return Near(s)||Window(s)&&(next-s>30||next==FirstNotice);
    }
    public string Caption(int s){
        if(!Near(s))return Range+" 예상";
        return s<Open?"균열 개방 예상 "+Playbook.Stamp(Open):"개방 예상 · 다리 확인";
    }
    public string Prefix(int s){return Near(s)&&s<Open?"약 "+(Open-s)+"초":"균열";}
 }
 partial class Coach {
    RiftClock rift=new RiftClock();
    bool hotRift,readingRift;
    int riftEpoch;
    double nextRift,awayAt=-100;
    bool ClockReady {get{return clock.Manual||clock.Synced&&!clock.Lost(Now);}}
    void MarkRift(){MarkRift(false);}
    void MarkRift(bool shortcut){
        int s=clock.Time(Now);
        if(s<650||(!ClockReady&&(!clock.Synced||Now-awayAt>2)))return;
        riftEpoch++;
        if(!shortcut&&rift.Near(s))rift.Reset();
        else {rift.Sync(s);if(sound)Chime();}
        Render(true);
    }
    void ShowRift(int s){
        if(rift.Open>s+20)rift.Reset();
        var button=Btn("Rift");
        button.Content=rift.Label(s);
        button.Foreground=rift.Near(s)?gold:green;
        button.ToolTip=rift.Near(s)?"예상 시각 해제":"게임의 균열 개방 예고가 뜰 때 누르면 20초 뒤로 맞춰요.  ·  Ctrl+F7";
        button.Focusable=button.IsHitTestVisible=s>=650&&(ClockReady||clock.Synced&&Now-awayAt<=2);
        if(currentGoal<0)return;
        Txt("SmNext").Text=ClockReady&&rift.Inline(s,Playbook.Goals[currentGoal].Time)?
            rift.Label(s):String.Format("{0}  ·  {1}",countdown[0].Text,Playbook.Goals[currentGoal].Label);
    }
    void PollRift(double now){
        int s=clock.Time(now);
        if(!hudOn||!ClockReady||readingRift||now<nextRift||s<650||rift.Open>=0&&s-rift.Open<280)return;
        nextRift=now+.56;readingRift=true;
        int gen=clock.Generation,epoch=riftEpoch,frames=framesVersion;
        ThreadPool.QueueUserWorkItem(delegate{
            bool? result=GameClock.RiftWarning();
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                readingRift=false;
                if(gen!=clock.Generation||epoch!=riftEpoch||frames!=framesVersion||!foreground||!ClockReady||Now-now>1.4)return;
                if(rift.Reading(result,s,now)){
                    if(sound)Chime();
                    Render(true);
                }
            }));
        });
    }
 }
}
