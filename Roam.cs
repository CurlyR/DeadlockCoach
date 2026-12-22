using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using D=System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach {
 // Approximate crossings in normalised HUD coordinates. Movement between lanes
 // is distinguished from standing in the jungle and from icons appearing once.
 internal sealed class Movement {
    public readonly LaneReturn Return=new LaneReturn();
    public int Lane=-1;
    public double LastPlayer=-100;
    int maybe=-1,votes;
    internal double AlertUntil=-100;
    public string Message="";
    public int VisibleHere;
    public D.PointF OriginSpot=new D.PointF(-1,-1);
    public static int Side(D.PointF p){
        if(p.Y<.213 || p.Y>.795 || p.X<0 || p.X>1)return -1;
        double mid=p.Y<.42?.555:p.Y>.59?.45:.5;
        if(p.X<.265||p.Y>.64&&p.X<.31)return 0;
        if(p.X>.735||p.Y>.64&&p.X>.69)return 2;
        if(Math.Abs(p.X-mid)<.118)return 1;
        return -1;
    }
    class Track {
       public D.PointF Pos;
       public int Start=-1,Hits;
       public float Origin;
       public double Seen,Begin;
       public bool Used;
    }
    List<Track> tracks=new List<Track>();
    int crowded;
    double last=-100;
    public void Step(D.PointF hero,D.PointF[] enemies,double now,int forced){
       if(now-last>1.8){maybe=-1;votes=0;crowded=0;tracks.Clear();}
       last=now;
       int observed=Side(hero);
       if(observed>=0){
          if(maybe==observed)votes++;
          else {votes=1;maybe=observed;}
          if(votes>=3){Lane=maybe;LastPlayer=now;}
       }else if(now-LastPlayer>1.5){maybe=-1;votes=0;}
       if(now-LastPlayer>10)Lane=-1;
       int home=forced>=0?forced:Lane;
       tracks.RemoveAll(t=>now-t.Seen>1.12);
       foreach(var track in tracks)track.Used=false;
       int count=0;
       foreach(var enemy in enemies){
          Track best=null;double distance=4;
          foreach(var tr in tracks){
             if(tr.Used)continue;
             double dx=enemy.X-tr.Pos.X,dy=enemy.Y-tr.Pos.Y;
             double d=dx*dx+dy*dy;
             double bound=Math.Min(.125,.046+.09*(now-tr.Seen));
             if(d<distance && d<bound*bound){best=tr;distance=d;}
          }
          if(best==null){best=new Track();tracks.Add(best);}
          int destination=Side(enemy);
          if(home>=0&&destination==home&&enemy.Y>=.28&&enemy.Y<.76)count++;
          if(best.Start<0||now-best.Begin>10){
              best.Start=destination;best.Origin=enemy.X;best.Begin=now;best.Hits=0;
          }
          best.Hits++;best.Pos=enemy;best.Seen=now;best.Used=true;
          if(home<0||best.Start<0||home==best.Start||best.Hits<4||now-best.Begin<.65)continue;
          double direction=home>best.Start?1:-1;
          double target=home==0?.175:home==1?.5:.825;
          if(enemy.Y<.27||enemy.Y>.74||(enemy.X-best.Origin)*direction<.134||Math.Abs(enemy.X-target)>.176)continue;
          OriginSpot=enemy;AlertUntil=now+6;
          Message=(direction>0?"왼쪽":"오른쪽")+"에서 적 접근 추정 · 뒤로 빠지고 핑";
          best.Start=home;best.Begin=now;best.Origin=enemy.X;
       }
       VisibleHere=count;
       crowded=count>=3?crowded+1:0;
       if(crowded>=2){OriginSpot=new D.PointF(-1,-1);AlertUntil=now+4;Message="내 라인에 적 3명 이상 추정 · 수비 핑";}
    }
    public static int YellowSide(D.Bitmap map){
        int n=map.Width,h=map.Height;
        var bits=map.LockBits(new D.Rectangle(0,0,n,h),ImageLockMode.ReadOnly,D.Imaging.PixelFormat.Format32bppRgb);
        int a=0,b=0;
        try{
            var line=new byte[n*4];
            for(int y=(int)(h*.59);y<(int)(h*.81);y+=2){
                Marshal.Copy(IntPtr.Add(bits.Scan0,bits.Stride*y),line,0,line.Length);
                for(int x=(int)(n*.1);x<n*.91;x+=2){
                    if(x>n*.365&&x<n*.635)continue;
                    int red=line[4*x+2],green=line[4*x+1],blue=line[4*x];
                    bool yellow=red>160&&green>140&&red>green&&red-green<75&&blue<green*.63;
                    bool lime=green>118&&green-red>22&&green-blue>37;
                    if(yellow&&x<n*.4||lime&&x>n*.6)a++;
                    if(yellow&&x>n*.6||lime&&x<n*.4)b++;
                }
            }
        }finally{map.UnlockBits(bits);}
        int min=Math.Max(8,n*n/12500);
        return a>b*1.75+min?0:b>a*1.75+min?1:-1;
    }
 }
 partial class Coach {
    bool tracking=true,manualFlip,showingRisk,returnOn=true;
    int returning=-1;
    static string ReturnText(int side){
        return (side==0?"왼쪽":side==1?"중앙":"오른쪽")+" 복귀 확인 · 적 병사 추정";
    }
    Movement movement=new Movement();
    int directionVotes;
    double lastDanger=-100,lastReturn=-100;
    static bool RoamWindow(int s){
       return (s>=165&&s<215)||(s>=240&&s<310)||(s>=480&&s<570)||(s>=780&&s<1080&&s%300>180&&s%300<270);
    }
    void See(ViewFrame f,double stamp){
       movement.Step(f.Me,f.Others,stamp,tracking?-1:lane);
       if(returnOn&&ClockReady&&(clock.Manual?clock.Running:!clock.Paused))
           movement.Return.Step(f.Me,stamp<movement.AlertUntil?0:f.WaveMask,tracking?-1:lane,stamp);
       else movement.Return.Clear();
       if(tracking&&movement.Lane>=0&&lane!=movement.Lane){
          lane=movement.Lane;currentDest="";manualPin=null;
       }
       if(!manualFlip&&f.Flip>=0){
          directionVotes=Math.Max(-4,Math.Min(4,directionVotes+(f.Flip==1?1:-1)));
          if(directionVotes==(flipped?-4:4)){flipped=!flipped;MakeMap();currentDest="";}
       }
       ObserveSlotPosition(f.Me,stamp);
       ObserveLoot(f,stamp);ObserveIntel(f,stamp);
    }
    void Explain(int s){
       bool found=MapLive&&movement.Lane>=0&&Now-movement.LastPlayer<4;
       bool risk=!Respawning&&MapLive&&Now<movement.AlertUntil&&(!tracking||found);
       int back=!Respawning&&!risk&&!LowHealth&&MapLive&&returnOn&&ClockReady&&(clock.Manual?clock.Running:!clock.Paused)?
           movement.Return.Alert(Now):-1;
       if(back!=returning){
           returning=back;currentDest="";DrawTarget(s);
           if(back>=0&&sound&&Now-lastReturn>15&&Now-lastDanger>10){Chime();lastReturn=Now;}
       }
       string side=lane==0?"왼쪽":lane==1?"중앙":"오른쪽";
       var banner=Txt("Situation");
       if(showingRisk!=risk){showingRisk=risk;currentDest="";DrawTarget(s);}
       if(risk){
          Get<Canvas>("Markers").Opacity=0;
          Txt("Destination").Text="이동을 멈추고 아군 쪽으로 물러나요";
       }
       Get<Border>("Warning").Visibility=risk||back>=0?Visibility.Visible:Visibility.Collapsed;
       if(risk)Txt("WarningDetail").Text="추격을 멈추고 우리 가디언 쪽으로 빠지며 위험 핑을 찍어요.";
       var alerts=Get<Canvas>("Alerts");alerts.Children.Clear();
       if(risk){
         Txt("WarningTitle").Text=movement.Message.Split('·')[0];
         if(movement.OriginSpot.X>0 && movement.AlertUntil-Now>4.1){
            var pt=movement.OriginSpot;
            Ring(alerts,pt.X*424,pt.Y*424,22,B("FF7E5D"),3);
         }
       }
       if(risk){
           banner.Text="로밍 주의   /   "+movement.Message;
           banner.Foreground=gold;
           Get<Border>("Signal").Background=B("532D25");
           if(sound&&Now-lastDanger>10){Chime();lastDanger=Now;}
       }else if(LowHealth){
           banner.Text="아군 쪽으로 후퇴 · 엄폐하고 회복";
           banner.Foreground=gold;
           Get<Border>("Signal").Background=B("483723");
       }else if(back>=0){
           string message=ReturnText(back);
           banner.Text=Txt("WarningTitle").Text=message;
           Txt("WarningDetail").Text="우리 쪽으로 병사가 밀려와요. 아군이 없다면 복귀하세요. "+objectives.Boost(s);
           Txt("Destination").Text="미니맵에서 아군과 병사 위치 확인";
           Get<Canvas>("Markers").Opacity=0;
           Get<Border>("Signal").Background=B("483723");
           banner.Foreground=gold;
       }else{
           string prefix=tracking?(found?side+" 추정":(MapLive?"라인 탐색 중":"라인 자동 인식")):side+" 선택";
           bool defend=RoamWindow(s)&&MapLive&&(found||!tracking)&&movement.VisibleHere>=2;
           bool support=!defend&&((s>=240&&s<270)||(s>=480&&s<570));
           string message=defend?"내 라인에 적 여럿 · 파트너 수비 먼저":
               support?"파트너가 안전하면 핑을 찍고 옆 라인 지원":
               s<180?"첫 교전은 파트너와 함께":s<240?"병사를 밀고 안전할 때만 상자 확인":
               s<360?"다리 쪽 아군 확인":s<480?"우리 가디언과 파트너 확인":
               s<720?"단지와 균열 쪽 아군 확인":RoamWindow(s)?"아군 병사가 닿은 라인에 가디언 확인":
               "병사를 밀고 아군에게 합류";
           banner.Text=prefix+"    /    "+message;
           Get<Border>("Signal").Background=support?B("263D37"):B("19272A");
           banner.Foreground=support?green:grey;
       }
       if(risk)Txt("SmTip").Text="로밍 주의 · 뒤로 빠지고 핑";
       else if(mini)Txt("SmTip").Text=back>=0?ReturnGuide(back,s):Txt("MainTip").Text;
       Btn("Track").Foreground=tracking?green:grey;
       Btn("Track").Background=tracking?B("233C36"):Brushes.Transparent;
       if(risk||back>=0)return;
       if(!QuietMap&&!LowHealth&&tracking&&!found&&MapLive&&manualPin==null&&s<475&&!hidePins){
           Get<Canvas>("Markers").Opacity=MapLive?.18:1;
           if(MapLive)Txt("Destination").Text="위치 확인 중 · 아래에서 라인 직접 선택 가능";
           currentDest="";
       } else Get<Canvas>("Markers").Opacity=1;
    }
 }
}

