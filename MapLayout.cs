using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using D = System.Drawing;
using Path = System.IO.Path;

namespace LaneCoach {
 partial class Coach {
    // The first three values adjust the instruction card only.
    const int RouteOption=3,CampOption=4,CompactOption=5;
    static readonly int[] layoutDefaults={100,0,100,1,1,0};
    int[] mapSettings=(int[])layoutDefaults.Clone();
    bool CampTimersEnabled{get{return mapSettings[CampOption]==1;}}
    bool CompactMinimap{get{return mapSettings[CompactOption]==1;}}
    static readonly string[] cardAnchors={"미니맵 위","화면 왼쪽","화면 오른쪽"};
    readonly Button[] layoutButtons=new Button[layoutDefaults.Length];
    Border mapExample;
    TextBlock mapStatus;
    string mapSettingsPath;
    bool ReadMapSettings(string raw){
        var p=raw.Trim().Split(' ');
        // Retain the previous card, route, timer and density preferences.
        if(p.Length==9)p=new[]{p[0],p[1],p[4],p[6],p[7],p[8]};
        if(p.Length!=layoutDefaults.Length)return false;
        var next=new int[p.Length];
        for(int i=0;i<p.Length;i++){
            int n;
            if(!int.TryParse(p[i],out n)||n<0)return false;
            if(i==0||i==2){
                if(n<80||n>(i==2?100:120)||n%10!=0)return false;
            } else if(n>(i==1?2:1))return false;
            next[i]=n;
        }
        mapSettings=next;return true;
    }
    void SaveMapSettings(){
        if(mapSettingsPath==null)return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(mapSettingsPath));
            File.WriteAllText(mapSettingsPath,String.Join(" ",mapSettings));
            mapStatus.Text=showOnGame?"이 PC에 자동 저장했어요":"저장 완료 · 게임 위 표시가 꺼져 있어요";
        }catch(IOException){mapStatus.Text="저장 실패 · 이번 실행에만 적용해요";}
        catch(UnauthorizedAccessException){mapStatus.Text="저장 실패 · 이번 실행에만 적용해요";}
    }
    void InitMapLayout(){
#if !TEST
        mapSettingsPath=Path.Combine(profileFolder,"map-layout-1.txt");
        try{
            if(File.Exists(mapSettingsPath)&&new FileInfo(mapSettingsPath).Length<80)
                ReadMapSettings(File.ReadAllText(mapSettingsPath));
        }catch(IOException){}catch(UnauthorizedAccessException){}
#endif
        win.Closed+=delegate{CampKey(false);};
        Bind("MapLayoutBtn",delegate{
            Modal("MapLayoutPane","미니맵 설정");
            mapStatus.Text=showOnGame?"게임 위에 표시 켜짐":"게임 위에 표시 꺼짐 · 큰 창에는 적용돼요";
            ShowLayout();
        });
        var body=Get<StackPanel>("MapLayoutPane");
        var columns=Row(419,24,-1);
        columns.Margin=new Thickness(0,14,0,14);
        var list=new StackPanel();
        Add(columns,list,0);
        string[] names={"안내 카드 크기","안내 카드 위치","안내 카드 불투명도","큰 창에서 왕복 경로 표시","캠프 타이머","게임 미니맵 간결하게"};
        for(int i=0;i<names.Length;i++){
            int index=i;
            var row=Row(-1,158);row.Height=56;
            Add(row,Text(names[i],17,white,true),0);
            var b=new Button{Margin=new Thickness(0,4,0,4),Foreground=green,
                ToolTip=i<3?"누르면 다음 값으로 바뀌어요.":i==CompactOption?"게임 미니맵에서 주변 전리품과 슬롯머신, 터널 표식을 줄여요.":"누르면 켜거나 끌 수 있어요."};
            b.Click+=delegate{CycleLayout(index);};
            Add(row,b,1);layoutButtons[index]=b;list.Children.Add(row);
        }
        var bottom=Row(-1,138);
        mapStatus=Text("",14,grey);mapStatus.TextWrapping=TextWrapping.Wrap;
        Add(bottom,mapStatus,0);
        var reset=new Button{Content="기본값 복원",Background=B("293D42"),Margin=new Thickness(0,8,0,0)};
        reset.Click+=delegate{mapSettings=(int[])layoutDefaults.Clone();SaveMapSettings();ShowLayout();};
        Add(bottom,reset,1);list.Children.Add(bottom);
        mapExample=new Border{Background=B("0C171A"),CornerRadius=new CornerRadius(12),Height=388,ClipToBounds=true};
        Add(columns,mapExample,2);
        body.Children.Add(columns);
        foreach(string line in new[]{
            "왕복 경로는 코치의 큰 창에서만 보여요. 초록 실선은 캠프 후보, 파란 점선은 라인 복귀 방향이에요.",
            "위치나 지도 방향을 확인할 수 없거나 전투 중이면 경로를 숨겨요. 벽과 층은 직접 확인하세요.",
            "캠프 아이콘이 사라지면 자동으로 시간을 재요. 직접 기록하거나 취소하려면 근처에서 Ctrl + Shift + F6을 누르세요.",
            "큰 지도에서는 Ctrl + Shift + 클릭으로 기록·취소해요. 소형 1분 25초 · 중형 4분 40초 · 대형 5분 20초 뒤 확인하세요."
        }){
            var tip=Text(line,15,grey);
            tip.Margin=new Thickness(0,3,0,3);body.Children.Add(tip);
        }
    }
    void CycleLayout(int i){
        if(i==0||i==2)mapSettings[i]=mapSettings[i]==(i==2?100:120)?80:mapSettings[i]+10;
        else mapSettings[i]=(mapSettings[i]+1)%(i==1?3:2);
        SaveMapSettings();ShowLayout();
    }
    void ShowLayout(){
        for(int i=0;i<layoutButtons.Length;i++){
            int n=mapSettings[i];
            var b=layoutButtons[i];
            b.Content=i==1?cardAnchors[n]:i<3?n+"%":n==1?"켬":"끔";
            b.Foreground=i<3||n==1?green:grey;b.Background=B(i<3||n==1?"21433C":"25383B");
        }
        var cv=new Canvas{Width=640,Height=388};
        mapExample.Child=new Viewbox{Child=cv};
        Put(cv,Text("게임 미니맵 예시",20,white,true),22,112);
        Put(cv,Text(CompactMinimap?"목표와 위험 경고 중심":"주변 전리품과 슬롯머신도 표시",16,green),22,150);
        Put(cv,new Border{Width=280,Height=1,Background=rule},22,198);
        Put(cv,Text("캠프 타이머",17,white,true),22,223);
        Put(cv,Text("00:18   30초 이내",16,CampTimersEnabled?gold:grey,true),22,263);
        Put(cv,Text("01:42   남은 시간",16,CampTimersEnabled?green:grey,true),22,300);
        var radar=new Canvas{Width=424,Height=424};
        Put(radar,new Image{Source=diagram,Width=424,Height=424},0,0);
        if(!CompactMinimap){
            var layer=new Canvas{Width=424,Height=424};
            BuildSlots(layer,false);Put(radar,layer,0,0);
        }
        if(CampTimersEnabled){
            var used=new List<Rect>();
            MapLabel(radar,used,jungle[15].Position,"00:18",gold);
            if(!CompactMinimap)MapLabel(radar,used,jungle[9].Position,"01:42",green);
        }
        Put(cv,new Viewbox{Child=radar,Width=272,Height=272},346,104);
        double cw=290*mapSettings[0]/100.0;
        var card=CreateCard();
        card.Width=cw;card.Height=cw*66/392;card.Opacity=mapSettings[2]/100.0;
        ((TextBlock)card.FindName("Time")).Text="09:42";
        ((TextBlock)card.FindName("Action")).Text="다음 다리 버프 시간 확인";
        ((TextBlock)card.FindName("Left")).Text="18초 후";
        ((TextBlock)card.FindName("Goal")).Text="다리 버프";
        ((Border)card.FindName("CashBox")).Visibility=Visibility.Collapsed;
        Put(cv,card,mapSettings[1]==1?22:618-cw,mapSettings[1]==0?96-card.Height:16);
    }
    static void Put(Canvas c,FrameworkElement v,double x,double y){
        Canvas.SetLeft(v,x);Canvas.SetTop(v,y);c.Children.Add(v);
    }
    OverlayLayout RegularLayout(D.Rectangle client){
        var p=new OverlayLayout(client,map);
        int w=Math.Min(client.Width-12,(int)Math.Round(p.Card.Width*mapSettings[0]/100.0));
        int h=(int)Math.Round(w*66.0/392);
        int x=mapSettings[1]==1?client.Left+10:mapSettings[1]==2?client.Right-w-10:p.Map.Left+(p.Map.Width-w)/2;
        int y=mapSettings[1]==0?p.Card.Bottom-h:client.Top+(int)(client.Height*.21);
        x=Math.Max(client.Left+6,Math.Min(client.Right-w-6,x));
        y=Math.Max(client.Top+6,Math.Min(client.Bottom-h-6,y));
        p.Card=new D.Rectangle(x,y,w,h);
        p.Bounds=D.Rectangle.Union(p.Map,p.Card);
        return p;
    }
    // API coordinates in world units, dl_midtown. Floor labels are used
    // only where the site name identifies a roof, lower room or upstairs.
    // https://api.deadlock-api.com/v1/assets/map
    sealed class JungleSite {
        public readonly Point Position;
        public readonly int Tier;
        public readonly string Floor;
        public JungleSite(int x,int y,int tier,string floor=""){
            Position=new Point(SlotCenterX+x*SlotScale,SlotCenterY-y*SlotScale);
            Tier=tier;Floor=floor;
        }
        public Point At(bool flip){return flip?slotTurn.Transform(Position):Position;}
        public string Label{get{return new[]{"소형","중형","대형"}[Tier]+(Floor==""?"":" "+Floor);}}
        public int Start{get{return 120+180*Tier;}}
        // https://deadlock.wiki/Denizens
        public int Cooldown{get{return Tier==0?85:Tier==1?280:320;}}
    }
    static readonly JungleSite[] jungle={
        new JungleSite(-7168,-1280,0),new JungleSite(6304,964,0),
        new JungleSite(-1297,928,0),new JungleSite(1408,-992,0),
        new JungleSite(-3318,-1260,1,"아래"),new JungleSite(7936,-2288,1),
        new JungleSite(4736,3728,1,"위층"),new JungleSite(-7959,2040,1),
        new JungleSite(-5024,-680,1,"아래"),new JungleSite(4288,1024,1,"아래"),
        new JungleSite(-4480,2560,1),new JungleSite(4480,-1920,1,"아래"),
        new JungleSite(1920,-3488,1),new JungleSite(-4480,-3840,1),
        new JungleSite(5696,-1728,1,"옥상"),new JungleSite(-5696,1664,1,"옥상"),
        new JungleSite(6304,2208,1,"옥상"),new JungleSite(-5824,-2400,1,"옥상"),
        new JungleSite(-5504,-3680,1,"위층"),new JungleSite(5824,3984,1,"위층"),
        new JungleSite(3776,1856,1),new JungleSite(-4000,-1696,1),
        new JungleSite(-1920,-864,1),new JungleSite(1952,832,1),
        new JungleSite(-8624,4264,1),new JungleSite(8000,-4736,1),
        new JungleSite(-2432,2560,1),new JungleSite(3808,3704,1),
        new JungleSite(3328,3712,1,"위층"),new JungleSite(-9248,0,2),
        new JungleSite(9184,0,2),new JungleSite(-4916,-1792,2),
        new JungleSite(4544,1856,2),new JungleSite(3872,-4000,2),
        new JungleSite(-3520,-4384,2),new JungleSite(3136,-3888,2),
        new JungleSite(2392,-2792,2),new JungleSite(-3808,4024,2),
        new JungleSite(-832,3904,2),new JungleSite(-2976,2560,2)
    };
    readonly int[] campDue=new int[jungle.Length];
    string campMessage="";
    double campUntil=-100,lastCampKey=-100;
    bool hotCamp,campRequested;
    void ResetMapLayoutMatch(){
        lastMapTick=lastDashboardTick=-1;Array.Clear(campDue,0,campDue.Length);
        foreach(var watch in campWatch)watch.Reset();
        Array.Clear(estimatedCamp,0,estimatedCamp.Length);campUntil=-100;lastCampKey=-100;
    }
    void CampKey(bool enable){
        if(enable==campRequested)return;
        campRequested=enable;
        if(!enable&&hotCamp)GameClock.UnregisterHotKey(hwnd,87);
        hotCamp=enable&&GameClock.RegisterHotKey(hwnd,87,0x4006,0x75);
        if(enable&&!hotCamp)CampMessage("Ctrl+Shift+F6 사용 중 · 기록 불가");
    }
    void CampMessage(string text){campMessage=text;campUntil=Now+3.2;}
    static int NearestCamp(Point player,bool flip){
        int result=-1;
        double closest=double.MaxValue,next=double.MaxValue;
        for(int i=0;i<jungle.Length;i++){
            double d=(player-jungle[i].At(flip)).Length;
            if(d<closest){next=closest;closest=d;result=i;}
            else if(d<next)next=d;
        }
        return closest<=15&&next-closest>=5?result:-1;
    }
    void MarkNearestCamp(){
        D.Rectangle client;
        if(!GameClock.ActiveClient(out client)||DraftActive||Respawning||
           !ClockMoving||Now-lastCampKey<.55||!CampTimersEnabled)return;
        lastCampKey=Now;
        int i=MapAligned&&client==lastClient&&KnownOrientation&&lootFlip==flipped&&
            lootHits>=2&&Now-lootAt<.8?NearestCamp(lootMe,flipped):-1;
        if(i<0){CampMessage("캠프 중앙에서 다시 시도하세요");return;}
        ToggleCamp(i,clock.Time(Now));
    }
    void MarkDashboardCamp(Point p){
        if(DraftActive||!CampTimersEnabled||MapSuspended)return;
        int i=NearestCamp(p,flipped);
        bool frozen=!foreground&&Now-awayAt<=5&&clock.FreshAt(awayAt);
        int s=clock.Time(Now);
        if(i<0)CampMessage("캠프 중앙을 클릭하세요");
        else if(!ClockReady&&!frozen&&!CampCooling(i,s))CampMessage("경기 시계를 먼저 연결하세요");
        else ToggleCamp(i,s);
        PaintHud(s);
    }
    bool CampCooling(int i,int seconds){
        int left=campDue[i]-seconds;
        return left>0&&left<=jungle[i].Cooldown&&seconds>=jungle[i].Start;
    }
    void UpdateCampTimers(int seconds){
        for(int i=0;i<campDue.Length;i++)if(campDue[i]>0&&!CampCooling(i,seconds)){
            if(seconds<campDue[i]-jungle[i].Cooldown)campWatch[i].Reset();
            SetCamp(i,0,false);
        }
    }
    void ToggleCamp(int i,int seconds){
        var site=jungle[i];
        if(seconds<site.Start){CampMessage("아직 등장 전이에요");return;}
        bool undo=CampCooling(i,seconds);
        campWatch[i].Reset();
        SetCamp(i,undo?0:seconds+site.Cooldown,false);
        CampMessage(site.Label+(undo?" 기록 취소":" · "+Stamp(campDue[i])+" 재확인"));
    }
    Canvas campLayer;
    int lastMapTick=-1,lastDashboardTick=-1;
    int routeSite=-1,routeLane;
    bool routeFlip;
    Point routePlayer;

    // Only draw on the dashboard, using a fresh, confirmed player position.
    // A camp destination is an estimate, not a guarantee of a clear path.
    int RouteCamp(int s){
        double now=Now;
        if(mapSettings[RouteOption]==0||DraftActive||s<120||!ClockMoving||!IntelSafe||
           !KnownOrientation||guardVotes<0||now-goodTime>.8||lootHits<2||!LootFresh(now)||
           lootMe.Y<179||lootMe.Y>311||movement.VisibleHere>=2||MissingHint!=""||
           tracking&&(movement.Lane<0||now-movement.LastPlayer>=3)||
           rift.Near(s)||objectives.Landing(s)!=""||ShopWindow(s)||s%300>=270)return -1;
        int choice=-1;double best=double.MaxValue;
        for(int i=0;i<jungle.Length;i++){
            var site=jungle[i];
            if(site.Tier>1||s<site.Start||CampCooling(i,s)||CampTimersEnabled&&campWatch[i].Empty)continue;
            Point spot=site.At(flipped);
            double fromHome=(spot-HomeGuards[lane]).Length;
            double dist=(spot-lootMe).Length;
            if(spot.Y<222||fromHome>78||dist>85)continue;
            double score=dist+.3*fromHome+site.Tier*15;
            if(score<best){choice=i;best=score;}
        }
        return choice;
    }
    void PaintDashboardRoute(int s){
        int next=RouteCamp(s);
        if(next==routeSite&&(next<0||routeLane==lane&&routeFlip==flipped&&routePlayer==lootMe))return;
        var layer=Get<Canvas>("RouteSites");
        layer.Children.Clear();
        routeSite=next;
        if(next<0)return;
        routeLane=lane;routeFlip=flipped;routePlayer=lootMe;
        Point spot=jungle[next].At(flipped),home=HomeGuards[lane];
        var blue=B("87C9FF");
        Leg(layer,lootMe,spot,green,false);Leg(layer,spot,home,blue,true);
        Ring(layer,spot.X,spot.Y,10,green,2.4);
        Ring(layer,home.X,home.Y,7,blue,2);
    }
    static void Leg(Canvas layer,Point a,Point b,Brush color,bool back){
        var dir=b-a;
        if(dir.Length<13)return;
        dir.Normalize();
        var normal=new Vector(-dir.Y,dir.X);
        var start=a+dir*4+normal*3;
        var end=b-dir*5+normal*3;
        foreach(bool shadow in new[]{true,false}){
            var line=new System.Windows.Shapes.Line{X1=start.X,Y1=start.Y,X2=end.X,Y2=end.Y,
                Stroke=shadow?ink:color,StrokeThickness=shadow?4.6:2.4};
            if(back&&!shadow)line.StrokeDashArray=new DoubleCollection{2,2};
            layer.Children.Add(line);
        }
        layer.Children.Add(new System.Windows.Shapes.Polygon{Fill=color,
            Points=new PointCollection{end,end-dir*7+normal*4,end-dir*7-normal*4}});
    }
    static bool MapLabel(Canvas layer,List<Rect> used,Point p,string word,Brush color){
        const int width=43;
        var offsets=new[]{new Point(0,-28),new Point(0,9),new Point(31,-9.5),new Point(-31,-9.5),
            new Point(-17,-28),new Point(17,-28),new Point(-17,9),new Point(17,9),
            new Point(-27,-28),new Point(27,-28),new Point(-27,9),new Point(27,9),
            new Point(-31,-28),new Point(31,-28),new Point(-31,9),new Point(31,9),
            new Point(0,-41),new Point(0,22)};
        foreach(var offset in offsets){
            var rect=new Rect(Math.Max(1,Math.Min(423-width,p.X+offset.X-width*.5)),p.Y+offset.Y,width,19);
            if(rect.Y<0||rect.Bottom>424||used.Any(a=>a.IntersectsWith(rect)))continue;
            var label=Text(word,12,color,true);label.TextAlignment=TextAlignment.Center;
            var holder=new Border{Background=ink,BorderBrush=color,BorderThickness=new Thickness(.65),
                CornerRadius=new CornerRadius(4),Width=width,Height=19,Child=label};
            Put(layer,holder,rect.X,rect.Y);used.Add(rect);return true;
        }
        return false;
    }
    void CampLabels(Canvas layer,int s,bool flip,bool detail){
        if(!campDue.Any(t=>t>s))return;
        // Dark labels must not cover other native icons in the next capture.
        var avoid=new List<Rect>();
        foreach(var location in jungle.Select(j=>j.At(flip)).Concat(
            Enumerable.Range(0,slotSites.Length).Select(i=>SoloPosition(i,flip))))
            avoid.Add(new Rect(location.X-6,location.Y-6,12,12));
        int remaining=detail?8:CompactMinimap?1:3;
        var recorded=Enumerable.Range(0,jungle.Length).Where(i=>CampCooling(i,s))
            .OrderBy(i=>estimatedCamp[i]).ThenByDescending(i=>s-campDue[i]+jungle[i].Cooldown<12)
            .ThenBy(i=>campDue[i]);
        foreach(int i in recorded){
            var spot=jungle[i].At(flip);
            Brush color=campDue[i]-s<=30?gold:green;
            if(!MapLabel(layer,avoid,spot,Stamp(campDue[i]-s),color))continue;
            // A full ring at a shared floor can cross a neighbouring vault.
            bool close=slotSites.Any(site=>(site.Center-jungle[i].Position).Length<13);
            if(close){
                var dot=new System.Windows.Shapes.Ellipse{Width=5,Height=5,Fill=color};
                Put(layer,dot,spot.X-2.5,spot.Y-2.5);
            }else Ring(layer,spot.X,spot.Y,7,color,1.65);
            if(--remaining==0)break;
        }
    }
    void PaintDashboardCamps(int s){
        bool clear=!DraftActive&&!MapSuspended&&IntelSafe&&CampTimersEnabled&&
            (clock.Manual||clock.Synced)&&(!MapLive||KnownOrientation&&guardVotes>=0);
        int key=clear?2*s+(flipped?1:0):-2;
        if(key!=lastDashboardTick){
            lastDashboardTick=key;
            var layer=Get<Canvas>("CampSites");layer.Children.Clear();
            if(clear)CampLabels(layer,s,flipped,true);
        }
        if(!DraftActive&&IntelSafe&&Now<campUntil)Txt("SlotStatus").Text=campMessage;
    }
    void PaintCamps(int s,bool aligned){
        bool clear=aligned&&IntelSafe&&CampTimersEnabled&&KnownOrientation&&guardVotes>=0&&ClockReady;
        int key=clear?4*s+2*mapSettings[CompactOption]+(flipped?1:0):-2;
        if(lastMapTick!=key){
            lastMapTick=key;campLayer.Children.Clear();
            if(clear)CampLabels(campLayer,s,flipped,false);
        }
        if(IntelSafe&&ClockReady&&Now<campUntil){
            var feedback=(TextBlock)liveCard.FindName("Action");
            feedback.Text=campMessage;feedback.Foreground=green;
        }
    }
 }
}
