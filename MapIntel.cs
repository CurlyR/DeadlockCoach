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
    static byte[] Mask(D.Bitmap map){
        int w=map.Width,h=map.Height;
        var result=new byte[N*N];
        var row=new byte[4*w];
        var column=new int[N];
        for(int x=0;x<N;x++)column[x]=4*((2*x+1)*w/(2*N));
        var bits=map.LockBits(new D.Rectangle(0,0,w,h),DI.ImageLockMode.ReadOnly,DI.PixelFormat.Format32bppRgb);
        try{
            for(int y=0;y<N;y++){
                int sy=(2*y+1)*h/(2*N);
                Marshal.Copy(IntPtr.Add(bits.Scan0,sy*bits.Stride),row,0,row.Length);
                for(int x=0;x<N;x++){
                    int j=column[x];result[y*N+x]=Color(row[j+2],row[j+1],row[j]);
                }
            }
        }finally{map.UnlockBits(bits);}
        return result;
    }
    static bool Vault(byte[] mask,int p){
        // A small hollow square with a light dot in the centre. Never treat
        // the adjacent neutral triangle or our purple corners as the glyph.
        int middle=0;
        for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)if(mask[p+j*N+i]==Silver)middle++;
        if(middle<2||middle>8)return false;
        int a=0,b=0,c=0,d=0,core=0;
        for(int i=-2;i<=2;i++){
            if(mask[p+i*N-3]==Silver||mask[p+i*N-4]==Silver)a++;
            if(mask[p+i*N+3]==Silver||mask[p+i*N+4]==Silver)b++;
            if(mask[p+i-3*N]==Silver||mask[p+i-4*N]==Silver)c++;
            if(mask[p+i+3*N]==Silver||mask[p+i+4*N]==Silver)d++;
            if(mask[p+i*N-2]==Dark)core++;
            if(mask[p+i*N+2]==Dark)core++;
            if(mask[p+i-2*N]==Dark)core++;
            if(mask[p+i+2*N]==Dark)core++;
        }
        return a>=2&&b>=2&&c>=2&&d>=2&&a+b+c+d>=15&&core>=9;
    }
    static int Slot(byte[] mask,Point center){
        int p=(int)center.Y*N+(int)center.X;
        for(int y=-4;y<=3;y++)for(int x=-4;x<=3;x++)
            if(Vault(mask,p+y*N+x))return 1;
        // A bright or coloured patch could be a player portrait or an
        // overlapping icon. Only dark empty terrain counts as clear.
        int dark=0;
        for(int y=-3;y<=3;y++)for(int x=-3;x<=3;x++)
            if(mask[p+y*N+x]==Dark)dark++;
        return dark>=47?-1:0;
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
        var m=Mask(crop);
        var data=new MapEvidence{Base=HomeBase(m)};
        // Friendly side in the bottom half, left/right lane colours swap.
        if(Diamond(m,68,245,8,Yellow|Lime))data.Guardians|=1;
        if(Diamond(m,214,244,8,Blue))data.Guardians|=2;
        if(Diamond(m,340,247,8,Yellow|Lime))data.Guardians|=4;
        if(Diamond(m,102,296,12,Yellow|Lime))data.Walkers|=1;
        if(Diamond(m,191,274,12,Blue))data.Walkers|=2;
        if(Diamond(m,314,302,12,Yellow|Lime))data.Walkers|=4;
        for(int side=0;side<2;side++)for(int i=5;i<11;i++){
            int visible=Slot(m,Coach.SoloPosition(i,side!=0));
            if(visible>0)data.Present[side]|=1<<i;
            if(visible<0)data.Empty[side]|=1<<i;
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
    readonly int[] predictedSlot=new int[11],restoredSlot=new int[11];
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
    // The first five entries are multi-machine or mixed camps. A partial
    // clear has no reliable visual signal, so those remain manual.
    internal static Point SoloPosition(int index,bool reverse){
        Point c=slotSites[index].Center;
        return reverse?new Point(2*SlotCenterX-c.X,2*SlotCenterY-c.Y):c;
    }
    void ClearIntel(){
        intelStamp=-100;intelSecond=-1;lastEvidence=null;structureHint="";
        Array.Clear(restoredSlot,0,restoredSlot.Length);
        for(int i=5;i<vaults.Length;i++)vaults[i].Forget();
        for(int i=0;i<3;i++)visibility[i]=new LaneVisibility();
    }
    void ResetIntel(){
        ClearIntel();Array.Clear(predictedSlot,0,predictedSlot.Length);
        Array.Clear(editedSlotUntil,0,editedSlotUntil.Length);
    }
    void SlotEdited(int index){
        if(index<5||index>=vaults.Length)return;
        predictedSlot[index]=restoredSlot[index]=0;
        vaults[index].Forget();editedSlotUntil[index]=Now+15;
    }
    bool EstimatedSlot(int index){
        return index>=5&&index<predictedSlot.Length&&predictedSlot[index]>0&&predictedSlot[index]==slotDue[index];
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
            for(int i=5;i<11;i++)
                if(EstimatedSlot(i)&&slotDue[i]>s&&(index<0||slotDue[i]<slotDue[index]))index=i;
            return index<0?"":"슬롯 추정 · "+slotSites[index].Name+" "+Stamp(slotDue[index]-s)+" 후";
        }
    }
    void ObserveIntel(ViewFrame frame,double stamp){
        if(frame==null||frame.Intel==null||!MapAligned||!ClockReady||frame.Alignment<0||Respawning||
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
        bool scan=autoSlots&&SlotsEnabled&&s>=480&&KnownOrientation&&frame.Me.X>0&&frame.Me.Y>0&&
            frame.Alignment==1&&(manualFlip||frame.Flip==(flipped?1:0));
        var player=new Point(frame.Me.X*424,frame.Me.Y*424);
        int side=flipped?1:0;
        for(int i=5;i<11;i++){
            if(!scan||editedSlotUntil[i]>0&&stamp<editedSlotUntil[i]){vaults[i].Forget();restoredSlot[i]=0;continue;}
            bool icon=(data.Present[side]&(1<<i))!=0;
            if(slotDue[i]>0){
                vaults[i].Forget();
                if(EstimatedSlot(i)){
                    restoredSlot[i]=icon?restoredSlot[i]+1:0;
                    if(restoredSlot[i]>=4&&slotDue[i]>s+5)slotDue[i]=predictedSlot[i]=0;
                }
                continue;
            }
            predictedSlot[i]=restoredSlot[i]=0;
            Point site=SoloPosition(i,flipped);
            double distance=(site-player).Length;
            bool clear=(data.Empty[side]&(1<<i))!=0&&data.Present[side]!=0;
            if(clear)foreach(var enemy in frame.Others)
                if((new Point(enemy.X*424,enemy.Y*424)-site).Length<20){clear=false;break;}
            int cleared=vaults[i].Observe(icon,clear,nearSlot==i&&distance<13,distance>20&&distance<72,s,stamp);
            if(cleared==0)continue;
            predictedSlot[i]=slotDue[i]=cleared+SlotCooldown;
            if(IntelSafe)SlotFeedback(slotSites[i].Name+" · "+Stamp(slotDue[i])+" 재생성 추정");
        }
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
