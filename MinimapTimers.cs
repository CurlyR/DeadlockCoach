using System;
using System.Linq;
using System.Windows;

namespace LaneCoach {
 // A clear is a transition, not a blank pixel. The initial state of an
 // already empty site has no known clear time. Never time across a gap.
 sealed class SiteWatch {
    int positive,negative,firstEmpty;
    double since,lastSeen;
    public bool Empty {get;private set;}
    public bool Visible(double now){return !Empty&&now-lastSeen<=8;}
    public void Interrupt(){
        positive=negative=0;lastSeen=-100;
    }
    public SiteWatch(){Interrupt();}
    public void Reset(){Interrupt();Empty=false;}
    public int Observe(int sample,int seconds,double stamp,out bool present){
        present=false;
        if(sample>0){
            negative=0;
            if(++positive>=2){
                lastSeen=stamp;Empty=false;
                present=positive>=4;
            }
            return 0;
        }
        positive=0;
        if(sample==0){negative=0;return 0;}
        if(negative++==0){since=stamp;firstEmpty=seconds;}
        if(negative<3||stamp-since<.42||Empty)return 0;
        Empty=true;
        return stamp-lastSeen<=45?firstEmpty:0;
    }
 }
 partial class Coach {
    readonly SiteWatch[] slotWatch=slotSites.Select(site=>new SiteWatch()).ToArray();
    readonly SiteWatch[] campWatch=jungle.Select(site=>new SiteWatch()).ToArray();
    readonly bool[] estimatedCamp=new bool[jungle.Length];
    void InterruptSites(){
        foreach(var watch in slotWatch)watch.Interrupt();
        foreach(var watch in campWatch)watch.Interrupt();
    }
    static bool Covered(ViewFrame f,Point p){
        if(f.Me.X>0&&(new Point(f.Me.X*424,f.Me.Y*424)-p).Length<14)return true;
        foreach(var enemy in f.Others)
            if((new Point(enemy.X*424,enemy.Y*424)-p).Length<15)return true;
        return false;
    }
    void ObserveSites(ViewFrame frame,int s,double stamp){
        int side=flipped?1:0;
        if(DraftActive||!KnownOrientation||(!manualFlip&&frame.Flip>=0&&frame.Flip!=side)){
            InterruptSites();
            for(int i=5;i<vaults.Length;i++)vaults[i].Forget();
            return;
        }
        var data=frame.Intel;
        for(int i=0;i<slotWatch.Length;i++){
            var watch=slotWatch[i];
            if(s<480||slotDisplay==SlotDisplay.Off){
                watch.Reset();if(i>=5)vaults[i].Forget();continue;
            }
            bool icon=(data.Present[side]&(1<<i))!=0;
            Point site=GlyphPoint(slotSites[i].Center,flipped);
            bool clear=!icon&&(data.Empty[side]&(1<<i))!=0&&!Covered(frame,site);
            bool restored;
            int cleared=watch.Observe(icon?1:clear?-1:0,s,stamp,out restored);
            if(restored&&EstimatedSlot(i))slotDue[i]=predictedSlot[i]=0;
            if(!autoSlots||slotDue[i]>s||editedSlotUntil[i]>0&&stamp<editedSlotUntil[i]){
                if(i>=5)vaults[i].Forget();
                continue;
            }
            // A close visit to a solo machine gives a better timestamp
            // when the player marker obscured the actual disappearance.
            if(i>=5&&frame.Me.X>0&&frame.Me.Y>0){
                double d=(new Point(frame.Me.X*424,frame.Me.Y*424)-site).Length;
                int local=vaults[i].Observe(icon,clear,nearSlot==i&&d<13,d>20&&d<72,s,stamp);
                if(cleared>0&&local>0)cleared=local;
            }
            if(cleared==0)continue;
            predictedSlot[i]=slotDue[i]=cleared+SlotCooldown;
            if(IntelSafe&&nearSlot==i)SlotFeedback(slotSites[i].Name+" · "+Stamp(slotDue[i])+" 재생성 추정");
        }
        bool valid=CampTimersEnabled&&frame.Camps!=null&&frame.Camps.Length==jungle.Length&&frame.CampsFlipped==flipped;
        for(int i=0;i<jungle.Length;i++){
            var site=jungle[i];var watch=campWatch[i];
            if(!valid||s<site.Start){watch.Interrupt();continue;}
            int sample=frame.Camps[i];
            if(sample<0&&Covered(frame,site.At(flipped)))sample=0;
            bool restored;
            int cleared=watch.Observe(sample,s,stamp,out restored);
            if(restored&&estimatedCamp[i])SetCamp(i,0,false);
            if(cleared>0&&!CampCooling(i,s))SetCamp(i,cleared+site.Cooldown,true);
        }
    }
    void SetCamp(int i,int due,bool automatic){
        campDue[i]=due;estimatedCamp[i]=automatic;
        lastMapTick=lastDashboardTick=-1;
    }
 }
}
