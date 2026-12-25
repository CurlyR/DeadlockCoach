using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using D=System.Drawing;
using DI=System.Drawing.Imaging;

namespace LaneCoach {
 // Each bit is a visible marker. An obscured or missing structure is not a kill.
 sealed class MapEvidence {
    public int Guardians,Walkers;
    public bool Base;
    public readonly int[] Present=new int[2],Empty=new int[2];
 }
 static class MapIntelReader {
    const int N=424;
    const byte Dark=1,Silver=2,Yellow=4,Lime=8,Blue=16,Cream=32;
    static byte Color(int r,int g,int b){
        if(r<106&&g<97&&b<106)return Dark;
        if(g>=97&&g<213&&r>g-56&&r<=g+9&&b>=g-45&&b<=g+14)return Silver;
        if(g>=153&&r>=190&&b<g-67)return Yellow;
        if(g>=133&&g>r+26&&g>b+48)return Lime;
        if(g>=122&&b>=147&&b>=g+5&&g>r+60)return Blue;
        if(g>183&&r>=207&&b>140&&r>b+14&&g>b+4)return Cream;
        return 0;
    }
    // Sample at HUD scale, retaining no image data after this call.
    static byte[] Mask(D.Bitmap map,MapBuffers work){
        int w=map.Width,h=map.Height;
        var result=work.Mask(N*N);
        var row=work.Pixels(4*w);
        var column=work.Columns;
        for(int x=0;x<N;x++)column[x]=4*((2*x+1)*w/(2*N));
        var bits=map.LockBits(new D.Rectangle(0,0,w,h),DI.ImageLockMode.ReadOnly,DI.PixelFormat.Format32bppRgb);
        try{
            for(int y=0;y<N;y++){
                int sy=(2*y+1)*h/(2*N);
                Marshal.Copy(IntPtr.Add(bits.Scan0,sy*bits.Stride),row,0,w*4);
                for(int x=0;x<N;x++){
                    int j=column[x];result[y*N+x]=Color(row[j+2],row[j+1],row[j]);
                }
            }
        }finally{map.UnlockBits(bits);}
        return result;
    }
    static int Rim(byte[] mask,int p,int step,int across){
        // HUD scaling shifts each side of the small square independently.
        int hits=0;
        for(int k=-2;k<=2;k++){
            int q=p+k*across;
            if(mask[q+step*2]==Silver||mask[q+step*3]==Silver||mask[q+step*4]==Silver)hits++;
        }
        return hits;
    }
    static bool Vault(byte[] mask,int p){
        // Start on the dot. The dark gap above AND below it separates a
        // vault from the neighbouring solid triangle and its tier bars.
        if(mask[p]!=Silver||(mask[p-N]!=Dark&&mask[p-2*N]!=Dark)||
           (mask[p+N]!=Dark&&mask[p+2*N]!=Dark))return false;
        int middle=0,hole=0;
        for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++){
            byte c=mask[p+y*N+x];
            if(x*x+y*y<=2){if(c==Silver)middle++;}
            else if(c==Dark)hole++;
        }
        if(middle<2||middle>8||hole<8)return false;
        int top=Rim(mask,p,-N,1),bottom=Rim(mask,p,N,1);
        if(top<3||bottom<3)return false;
        int left=Rim(mask,p,-1,N),right=Rim(mask,p,1,N);
        return left>=1&&right>=1&&top+bottom+left+right>=13;
    }
    static int Slot(byte[] mask,Point center,bool reverse){
        int p=(int)center.Y*N+(int)center.X;
        for(int y=-4;y<=4;y++)for(int x=-4;x<=4;x++)
            if(Vault(mask,p+y*N+x))return 1;
        // Allow for the measured HUD offset from the world coordinates.
        // A portrait, overlapping label or partial glyph is inconclusive.
        for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
            byte c=mask[p+y*N+x];
            if(c!=Dark&&c!=Silver)return 0;
        }
        p+=reverse?-N:2*N+1;
        int fringe=0;
        for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++){
            if(x*x+y*y==8)continue; // Ignore the overlay corners.
            byte c=mask[p+y*N+x];
            if(c==Dark)continue;
            // The tip of the adjacent garage triangle can touch the edge.
            if(c!=Silver||x*x+y*y<=2||++fringe>1)return 0;
        }
        return -1;
    }
    static bool Diamond(byte[] map,int x,int y,int radius,int color){
        // Support solid and hollow team diamonds. Require diagonals and
        // dark corners to reject shops, the lane stroke and trooper dots.
        for(int dy=-4;dy<=4;dy+=2)for(int dx=-4;dx<=4;dx+=2){
            int p=(y+dy)*N+x+dx,edge=0,outer=0,sides=0;
            for(int sy=-1;sy<=1;sy+=2)for(int sx=-1;sx<=1;sx+=2){
                int hits=0;
                for(int k=2;k<radius-1;k++){
                    int q=p+sy*N*k+sx*(radius-k);
                    if((map[q]&color)!=0||(map[q-sx]&color)!=0||(map[q+sx]&color)!=0)hits++;
                    if((map[q+sx*6]&color)!=0)outer++;
                }
                if(hits>=radius-5)sides++;
                edge+=hits;
            }
            if(sides>=3&&edge>=3*(radius-3)&&outer<=(radius-3))return true;
        }
        return false;
    }
    static bool HomeBase(byte[] map){
        // White arc of the allied Patron, independent of its current phase.
        for(int dy=-4;dy<=4;dy+=2)for(int dx=-4;dx<=4;dx+=2){
            int p=(374+dy)*N+191+dx,count=0;
            for(int side=-1;side<=1;side+=2){
                if(map[p+side*21+4*N]==Cream)count++;
                if(map[p+side*19+10*N]==Cream)count++;
                if(map[p+side*15+16*N]==Cream)count++;
                if(map[p+side*8+20*N]==Cream)count++;
            }
            if(count>=6&&map[p+30*N]!=Cream&&map[p-16*N]!=Cream)return true;
        }
        return false;
    }
    public static MapEvidence Read(D.Bitmap crop){
        if(crop==null||crop.Width<244||crop.Width!=crop.Height||crop.Width>4096)return null;
        using(var work=MapBuffers.Rent())return Analyze(Mask(crop,work));
    }
    static MapEvidence Analyze(byte[] m){
        var data=new MapEvidence{Base=HomeBase(m)};
        // Friendly side in the bottom half, left/right lane colours swap.
        if(Diamond(m,68,245,8,Yellow|Lime))data.Guardians|=1;
        if(Diamond(m,214,244,8,Blue))data.Guardians|=2;
        if(Diamond(m,340,247,8,Yellow|Lime))data.Guardians|=4;
        if(Diamond(m,102,296,12,Yellow|Lime))data.Walkers|=1;
        if(Diamond(m,191,274,12,Blue))data.Walkers|=2;
        if(Diamond(m,314,302,12,Yellow|Lime))data.Walkers|=4;
        for(int side=0;side<2;side++){
            // Multi-machine and mixed sites also show one vault glyph.
            for(int i=0;i<11;i++){
                int visible=Slot(m,Coach.SoloPosition(i,side!=0),side!=0);
                if(visible>0)data.Present[side]|=1<<i;
                if(visible<0)data.Empty[side]|=1<<i;
            }
            // A translated crop can pass the relative rotation/scale check.
            // Require an absolute landmark before committing any absences.
            if(!data.Base&&data.Walkers==0&&data.Guardians==0&&data.Present[side]==0)
                data.Empty[side]=0;
        }
        return data;
    }
 }

 // A loss in one lane is not an alert if the same number of opposing
 // heroes remains visible elsewhere. Never extrapolate their destination.
 sealed class LaneVisibility {
    int baseline=-1,total,stable,missing,lost,previousCount;
    double start,disappeared,lastAlert=-100,until=-100;
    public int Count(double now){return now<until?lost:0;}
    public void Observe(int count,int all,double stamp){
        if(count>=previousCount)until=-100;
        if(count>=baseline){
            if(count!=baseline){stable=0;start=stamp;}
            baseline=count;total=all;stable++;missing=0;
            return;
        }
        if(stable<3||stamp-start<.55||all>=total){
            baseline=count;stable=1;total=all;start=stamp;missing=0;until=-100;
            return;
        }
        if(missing++==0)disappeared=stamp;
        if(missing<4||stamp-disappeared<.8)return;
        if(stamp-lastAlert>=12){
            previousCount=baseline;lost=Math.Min(baseline-count,total-all);until=stamp+3.5;lastAlert=stamp;
        }
        baseline=count;total=all;stable=1;start=stamp;missing=0;
    }
 }
 sealed class VaultHistory {
    double seen=-100,near=-100,entered=-100,empty=-100;
    int samples,close,blank,lastNear;
    public void Forget(){seen=near=entered=empty=-100;samples=close=blank=lastNear=0;}
    public int Observe(bool glyph,bool clear,bool nearby,bool departed,int seconds,double stamp){
        if(glyph){
            samples=stamp-seen<=.8?samples+1:1;
            seen=stamp;blank=0;
            if(samples>=2){close=0;entered=near=-100;}
        }
        if(samples<2||stamp-seen>16)return 0;
        if(nearby){
            if(close==0&&stamp-seen>4)return 0;
            if(stamp-near>.8){entered=stamp;close=0;}
            near=stamp;lastNear=seconds;close++;
        }
        if(!clear||!departed||close<3||near-entered<.65||stamp-near>4||glyph){
            blank=0;return 0;
        }
        if(blank++==0)empty=stamp;
        if(blank<3||stamp-empty<.50)return 0;
        int estimated=lastNear;
        Forget();return estimated;
    }
 }
 partial class Coach {
    bool showTunnels,autoSlots=true,showBridgeTime=true,showMissing=true;
    readonly int[] predictedSlot=new int[11];
    readonly double[] editedSlotUntil=new double[11];
    readonly VaultHistory[] vaults=CreateHistories();
    readonly LaneVisibility[] visibility={new LaneVisibility(),new LaneVisibility(),new LaneVisibility()};
    MapEvidence lastEvidence;
    double intelStamp=-100;
    bool intelFlip;
    int intelSecond=-1;
    string structureHint="";
    static VaultHistory[] CreateHistories(){
        var a=new VaultHistory[11];
        for(int i=5;i<a.Length;i++)a[i]=new VaultHistory();
        return a;
    }
    internal static Point SoloPosition(int index,bool reverse){
        Point c=slotSites[index].Center;
        return reverse?new Point(2*SlotCenterX-c.X,2*SlotCenterY-c.Y):c;
    }
    void ClearIntel(){
        intelStamp=-100;intelSecond=-1;lastEvidence=null;structureHint="";
        InterruptSites();
        for(int i=5;i<vaults.Length;i++)vaults[i].Forget();
        for(int i=0;i<3;i++)visibility[i]=new LaneVisibility();
    }
    void ResetIntel(){
        ClearIntel();Array.Clear(predictedSlot,0,predictedSlot.Length);
        Array.Clear(editedSlotUntil,0,editedSlotUntil.Length);
    }
    void SlotEdited(int index){
        if(index<0||index>=vaults.Length)return;
        predictedSlot[index]=0;slotWatch[index].Reset();
        if(index>=5)vaults[index].Forget();
        editedSlotUntil[index]=Now+15;
    }
    bool EstimatedSlot(int index){
        return index>=0&&index<predictedSlot.Length&&predictedSlot[index]>0&&predictedSlot[index]==slotDue[index];
    }
    bool IntelSafe{get{return !hidePins&&!Respawning&&!InCombat&&!showingRisk&&returning<0&&!LowHealth;}}
    bool IntelFresh{get{return ClockReady&&MapAligned&&Now-intelStamp<.9;}}
    bool KnownOrientation{get{return manualFlip||(flipped?directionVotes>=2:directionVotes<=-2);}}
    static string VisibleCount(int mask){
        if(mask==0)return "—";
        if(mask==7)return "3";
        return ((mask&1)>0?"좌":"")+((mask&2)>0?"중":"")+((mask&4)>0?"우":"");
    }
    string StructureHint{get{return IntelFresh?structureHint:"";}}
    string MissingHint{
        get{
            if(!showMissing||!IntelFresh||!IntelSafe)return "";
            for(int i=0;i<3;i++){
                int count=visibility[i].Count(Now);
                if(count>0)return (i==0?"왼쪽":i==1?"중앙":"오른쪽")+" 적 "+count+"명 시야 이탈 추정";
            }
            return "";
        }
    }
    int BridgeLeft(int seconds){
        int remaining=300-seconds%300;
        return showBridgeTime&&ClockReady&&IntelSafe&&remaining<=20?remaining:0;
    }
    string BridgeCountdown{
        get{
            int left=BridgeLeft(clock.Time(Now));
            return left==0?"":"다리 버프 "+left+"초 전";
        }
    }
    string IntelStatus{
        get{
            if(!ClockReady||!SlotsEnabled)return "";
            int index=-1,s=clock.Time(Now);
            for(int i=0;i<11;i++)
                if(EstimatedSlot(i)&&slotDue[i]>s&&(index<0||slotDue[i]<slotDue[index]))index=i;
            return index<0?"":"슬롯 추정 · "+slotSites[index].Name+" "+Stamp(slotDue[index]-s)+" 후";
        }
    }
    void ObserveIntel(ViewFrame frame,double stamp){
        if(DraftActive||frame==null||frame.Intel==null||!MapAligned||!ClockReady||frame.Alignment<0||Respawning||
           !(clock.Manual?clock.Running:!clock.Paused)){
            if(lastEvidence!=null)ClearIntel();
            return;
        }
        int s=clock.Time(stamp);
        if(stamp-intelStamp>.85||stamp<=intelStamp||flipped!=intelFlip||s<intelSecond-1||s>intelSecond+2)ClearIntel();
        intelStamp=stamp;intelFlip=flipped;intelSecond=s;
        MapEvidence data=frame.Intel;
        if(lastEvidence!=null){
            int guards=lastEvidence.Guardians&data.Guardians,walkers=lastEvidence.Walkers&data.Walkers;
            bool home=lastEvidence.Base&&data.Base;
            structureHint=guards==0&&walkers==0&&!home?"":
                "아군 가디언 "+VisibleCount(guards)+" · 워커 "+VisibleCount(walkers)+(home?" · 본진 표시":" · 본진 —");
        }
        lastEvidence=data;
        var counts=new int[3];
        foreach(var enemy in frame.Others){
            int l=Movement.Side(enemy);if(l>=0)counts[l]++;
        }
        for(int l=0;l<3;l++)visibility[l].Observe(counts[l],frame.Others.Length,stamp);
        ObserveSites(frame,s,stamp);
    }

    // Approximate shared underground entrances only. No small-hero vents,
    // floor guessing or third-party minimap art. Source coordinates in thousandths:
    // https://deadlock-boosting.com/blog/deadlock-tunnels (Oct 2026).
    static readonly int[] entrances={
        350,461,292,481,350,411,331,440,389,408,
        708,492,748,452,773,404,634,414,580,412,
        295,648,474,592,238,615,252,541,292,503,
        430,588,707,518,648,537,681,555
    };
    static readonly Geometry tunnelArch=Geometry.Parse("M1 8 V5 A4 4 0 0 1 9 5 V8 L7 8 V5 A2 2 0 0 0 3 5 V8 Z");
    static readonly Brush tunnelTint=B("9DEAFF");
    Point Entrance(int i){
        Point p=new Point(SlotCenterX+(entrances[i*2]-500)*.383,SlotCenterY+(entrances[i*2+1]-500)*.383);
        return flipped?slotTurn.Transform(p):p;
    }
    void PaintIntel(Canvas layer,int seconds,bool aligned){
        bool largeMap=layer.Name=="IntelSites";
        bool example=largeMap&&!MapLive&&!MapSuspended&&!foreground;
        bool active=IntelSafe&&!MapSuspended&&(example||aligned&&MapAligned);
        int left=active?BridgeLeft(seconds):0;
        int points=0;
        if(active&&showTunnels&&(example||KnownOrientation)){
            if(largeMap)points=(1<<(entrances.Length/2))-1;
            else if(IntelFresh&&lootHits>=2&&Now-lootAt<.8&&flipped==lootFlip){
                for(int k=0;k<2;k++){
                    double best=66;
                    int nearest=-1;
                    for(int i=0;i<entrances.Length/2;i++){
                        if((points&(1<<i))!=0)continue;
                        double d=(Entrance(i)-lootMe).Length;
                        if(d>15&&d<best){best=d;nearest=i;}
                    }
                    if(nearest<0)break;
                    points|=1<<nearest;
                }
            }
        }
        int key=points|(left<<20)|(flipped?1<<26:0);
        if(layer.Tag is int&&(int)layer.Tag==key)return;
        layer.Tag=key;layer.Children.Clear();layer.IsHitTestVisible=false;
        for(int i=0;i<entrances.Length/2;i++){
            if((points&(1<<i))==0)continue;
            Point e=Entrance(i);
            var mark=new System.Windows.Shapes.Path{Data=tunnelArch,Fill=tunnelTint,Stroke=ink,StrokeThickness=.85};
            Canvas.SetLeft(mark,e.X-5);Canvas.SetTop(mark,e.Y-5);layer.Children.Add(mark);
        }
        if(left==0)return;
        for(int i=0;i<2;i++){
            var label=Text(left.ToString(),11,left<=10?danger:gold,true);
            label.TextAlignment=TextAlignment.Center;
            var badge=new Border{Background=ink,CornerRadius=new CornerRadius(4),Width=19,Height=15,Child=label};
            Canvas.SetLeft(badge,i==0?161:245);Canvas.SetTop(badge,i==0?202:206);
            layer.Children.Add(badge);
        }
    }
 }
}
