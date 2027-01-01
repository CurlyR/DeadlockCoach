using System;
using System.IO;
using System.Threading;
using System.Linq;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 // The top bar groups both teams into pairs, from the viewer's left.
 // The initial assignment survives rotations; it is not proof of current location.
 internal sealed class LaneRoster {
    readonly int[] pending=new int[12],confirmed=new int[12];
    double sampled=-100;
    internal int Enemy(int i){return confirmed[6+i];}
    internal int EnemyPair(int self){
        int slot=self==0?-1:Array.IndexOf(confirmed,self,0,6);
        return slot<0?-1:slot/2*2;
    }
    internal void Break(){sampled=-100;Array.Clear(pending,0,12);}
    internal void Reset(){Break();Array.Clear(confirmed,0,12);}
    internal bool Observe(TopBarFrame f,double now){
        if(f==null||f.Matched<5){Break();return false;}
        if(now<=sampled+.16)return false;
        if(now-sampled>2.25)Break();
        sampled=now;
        for(int i=0;i<12;i++){
            int id=f.Heroes[i];
            if(id!=0&&Array.IndexOf(f.Heroes,id)!=Array.LastIndexOf(f.Heroes,id)){Break();return false;}
        }
        bool changed=false;
        for(int i=0;i<12;i++){
            int id=f.Heroes[i];
            if(id!=0&&pending[i]==id){
                if(confirmed[i]!=0&&confirmed[i]!=id){
                    // A changed lineup cannot borrow any unread slots from the old one.
                    Array.Clear(confirmed,0,12);changed=true;break;
                }
                int previous=Array.IndexOf(confirmed,id);
                if(previous>=0&&previous!=i){
                    Array.Clear(confirmed,0,12);changed=true;break;
                }
            }
        }
        for(int i=0;i<12;i++){
            int id=f.Heroes[i];
            if(id!=0&&pending[i]==id)confirmed[i]=id;
            pending[i]=id;
        }
        return changed;
    }
    internal void Project(int self,int[] manual,int[] automatic){
        Array.Clear(automatic,0,4);
        if(self==0)return;
        int slot=Array.IndexOf(confirmed,self,0,6);
        if(slot<0)return;
        int start=6+(slot/2)*2;
        int partner=confirmed[slot^1];
        if(manual[1]==0&&partner!=0&&!manual.Contains(partner))automatic[1]=partner;
        for(int i=2;i<=3;i++){
            if(manual[i]!=0)continue;
            int id=confirmed[start+i-2];
            // When the user puts the other opponent here, keep its partner
            // in the free slot. Never move a manually selected hero.
            int other=5-i;
            if(id!=0&&manual[other]==id)id=confirmed[start+other-2];
            if(id!=0&&!manual.Contains(id))automatic[i]=id;
        }
    }
 }

 partial class Coach {
    readonly LaneRoster topRoster=new LaneRoster();
    readonly int[] laneDetected=new int[4];
    UltimateTracker ultimates;
    bool scanOn=true,barBusy,barActive;
    int barEpoch,ultMode;
    double nextBar;
    string scanSettings=null;
    // The lobby may hide enemy changes. A tentative partner is only a hint.
    int waitingSlot=-1,waitingAlly,previewAlly,waitingSelf;
    double waitingAt=-100;
    bool BeforeStart {get{return !clock.Manual&&!clock.Synced||clock.Time(Now)==0;}}
    int PreviewAlly {get{return previewAlly!=0&&BeforeStart&&waitingSelf==LaneId(0)&&lanePicks[1]==0&&
        !LaneOccupied(previewAlly,1)&&Now-waitingAt<=2.25?previewAlly:0;}}
    void ClearWaiting(){
        waitingSlot=-1;waitingAlly=previewAlly=waitingSelf=0;waitingAt=-100;
    }
    void ReadWaiting(TopBarFrame frame,double now){
        int self=LaneId(0);
        int slot=self==0?-1:Array.IndexOf(frame.Heroes,self,0,6);
        if(slot<0||frame.Heroes[slot^1]==0){ClearWaiting();return;}
        int ally=frame.Heroes[slot^1];
        previewAlly=waitingSelf==self&&waitingSlot==slot&&waitingAlly==ally&&
                    now-waitingAt>=.16&&now-waitingAt<=2.25?ally:0;
        waitingSelf=self;waitingSlot=slot;waitingAlly=ally;waitingAt=now;
    }
    bool ScanEnabled {get{return scanOn&&autoHero&&hudOn&&!DraftActive;}}
    void InitTopBar(){
        ultimates=new UltimateTracker(ResourceText("ultimate-times.tsv"),builds);
#if !TEST
        scanSettings=Path.Combine(profileFolder,"top-bar.txt");
        try{
            if(File.Exists(scanSettings)&&new FileInfo(scanSettings).Length<=16){
                var values=File.ReadAllText(scanSettings).Trim().Split(' ');
                int mode;
                if(values.Length==2&&int.TryParse(values[1],out mode)&&mode>=0&&mode<=2){
                    scanOn=values[0]!="0";ultMode=mode;
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
#endif
        InitUltimatePanel();
        Bind("LaneScan",delegate{
            if(!hudOn){Btn("Tune").RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));return;}
            if(!autoHero){SwitchPreference(15);scanOn=true;}
            else scanOn=!scanOn;
            ResetTopBar();SaveTopBar();PaintLanePanel(clock.Time(Now));
        });
        Bind("UltMode",delegate{ultMode=(ultMode+1)%3;SaveTopBar();PaintLanePanel(clock.Time(Now));});
    }
    void SaveTopBar(){
        if(scanSettings==null)return;
        try{
            Directory.CreateDirectory(profileFolder);
            File.WriteAllText(scanSettings,(scanOn?"1 ":"0 ")+ultMode);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void ProjectLane(){
        int self=LaneId(0);
        bool mismatch=CurrentHero!=null&&CurrentHero.Id!=self;
        topRoster.Project(!ScanEnabled||mismatch?0:self,lanePicks,laneDetected);
    }
    void BreakTopBar(){
        barEpoch++;barActive=false;ClearWaiting();
        topRoster.Break();
        if(ultimates!=null)ultimates.Break();
    }
    void ResetTopBar(){
        BreakTopBar();nextBar=0;topRoster.Reset();
        Array.Clear(laneDetected,0,4);laneKey=null;
        ClearDetectedCounters();
    }
    void AcceptTop(TopBarFrame frame,int s,double now){
        if(!ScanEnabled||frame==null||frame.Matched<5){BreakTopBar();PaintLanePanel(s);return;}
        if(s<=0){
            topRoster.Reset();ultimates.Break();
            ReadWaiting(frame,now);PaintLanePanel(0);return;
        }
        ClearWaiting();
        if(topRoster.Observe(frame,now))ultimates.Reset();
        for(int i=0;i<6;i++){
            int id=frame.Heroes[6+i],old=topRoster.Enemy(i);
            // Never transfer the status of a portrait that is obscured or changing.
            if(old!=0&&id!=old)ultimates.Observe(old,new EyeReading(),s,now);
            if(id!=0)ultimates.Observe(id,frame.Eyes[i],s,now);
        }
        PaintLanePanel(s);
    }
    bool CanReadTop {get{return ScanEnabled&&foreground&&!tabHeld&&!Blocking&&!closing&&
        (ClockMoving||(!clock.Manual&&!clock.Synced&&LaneId(0)!=0));}}
    void PollTopBar(bool active,double now,D.Rectangle client){
        if(!active||!CanReadTop){if(barActive){BreakTopBar();nextBar=0;}return;}
        if(barBusy||now<nextBar)return;
        barActive=barBusy=true;
        int gen=clock.Generation,version=framesVersion,epoch=barEpoch,s=clock.Time(now);
        nextBar=now+(s<90?.47:.84);
        ThreadPool.QueueUserWorkItem(delegate{
            var frame=GameClock.ReadTopBar(client);
            if(closing)return;
            win.Dispatcher.BeginInvoke(new Action(delegate{
                barBusy=false;
                if(epoch!=barEpoch||!CanReadTop||gen!=clock.Generation||version!=framesVersion||Now-now>1.1)return;
                if((s==0)!=BeforeStart)return;
                AcceptTop(frame,s,now);
            }));
        });
    }
 }
}
