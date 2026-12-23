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
    // Normal play keeps the native map untouched. Only the instruction card
    // changes size or position. Tab gets its own click-through snapshot panel.
    static readonly int[] layoutDefaults={100,0,100,0,100,1,1,1,0};
    int[] mapSettings=(int[])layoutDefaults.Clone();
    static readonly string[] cardAnchors={"미니맵 위","화면 왼쪽","화면 오른쪽"};
    static readonly string[] tabAnchors={"왼쪽","가운데","오른쪽"};
    readonly Button[] layoutButtons=new Button[9];
    Border mapExample;
    TextBlock mapStatus;
    string mapSettingsPath;
    bool ReadMapSettings(string raw){
        var p=raw.Trim().Split(' ');
        if(p.Length!=layoutDefaults.Length)return false;
        var next=new int[p.Length];
        for(int i=0;i<p.Length;i++){
            int n;
            if(!int.TryParse(p[i],out n)||n<0)return false;
            if(i==0||i==2||i==4){
                if(n<80||n>(i==4?100:120)||n%10!=0)return false;
            } else if(n>(i<4?2:1))return false;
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
            mapStatus.Text=showOnGame?"게임 위에 표시 켜짐":"상단의 ‘게임 위에 표시’를 켜면 적용돼요";
            ShowLayout();
        });
        var body=Get<StackPanel>("MapLayoutPane");
        var columns=Row(419,24,-1);
        columns.Margin=new Thickness(0,14,0,14);
        var list=new StackPanel();
        Add(columns,list,0);
        string[] names={"평소 안내 카드 크기","평소 안내 카드 위치","Tab 확대 크기","Tab 확대 위치","배경 농도","Tab 상세 지도","Tab 왕복 동선","캠프 타이머","평소 간결하게"};
        for(int i=0;i<names.Length;i++){
            int index=i;
            var row=Row(-1,158);row.Height=52;
            Add(row,Text(names[i],17,white,true),0);
            var b=new Button{Margin=new Thickness(0,4,0,4),Foreground=green,
                ToolTip=i<5?"누르면 다음 값으로 바뀌어요.":i==8?"게임 미니맵에서 주변 전리품과 슬롯머신, 터널 표식을 줄여요.":"누르면 켜거나 끌 수 있어요."};
            b.Click+=delegate{CycleLayout(index);};
            Add(row,b,1);layoutButtons[index]=b;list.Children.Add(row);
        }
        var bottom=Row(-1,138);
        mapStatus=Text("",14,grey);mapStatus.TextWrapping=TextWrapping.Wrap;
        Add(bottom,mapStatus,0);
        var reset=new Button{Content="기본값 복원",Background=B("293D42"),Margin=new Thickness(0,8,0,0)};
        reset.Click+=delegate{mapSettings=(int[])layoutDefaults.Clone();SaveMapSettings();ShowLayout();};
        Add(bottom,reset,1);list.Children.Add(bottom);
        mapExample=new Border{Background=B("0C171A"),CornerRadius=new CornerRadius(12),Height=522,ClipToBounds=true};
        Add(columns,mapExample,2);
        body.Children.Add(columns);
        foreach(string line in new[]{
            "Tab을 누르면 직전 미니맵을 최대 5초간 확대해요. 지도 방향이나 배치를 확인할 수 없으면 위치를 표시하지 않아요.",
            "초록 실선은 캠프 후보, 파란 점선은 라인 복귀 방향이에요. 벽과 층은 직접 확인하고 적이 보이면 복귀하세요.",
            "캠프 아이콘이 사라지면 자동으로 시간을 재요. 직접 기록하거나 취소하려면 근처에서 Ctrl + Shift + F6을 누르세요.",
            "큰 지도에서는 Ctrl + Shift + 클릭으로 기록·취소해요. 소형 1분 25초 · 중형 4분 40초 · 대형 5분 20초 뒤 확인하세요."
        }){
            var tip=Text(line,15,grey);
            tip.Margin=new Thickness(0,3,0,3);body.Children.Add(tip);
        }
    }
    void CycleLayout(int i){
        if(i==0||i==2||i==4)mapSettings[i]=mapSettings[i]==(i==4?100:120)?80:mapSettings[i]+10;
        else mapSettings[i]=(mapSettings[i]+1)%(i<4?3:2);
        SaveMapSettings();ShowLayout();
    }
    void ShowLayout(){
        for(int i=0;i<layoutButtons.Length;i++){
            int n=mapSettings[i];
            var b=layoutButtons[i];
            b.Content=i==1?cardAnchors[n]:i==3?tabAnchors[n]:i<5?n+"%":n==1?"켬":"끔";
            b.Foreground=i<5||n==1?green:grey;b.Background=B(i<5||n==1?"21433C":"25383B");
        }
        var cv=new Canvas{Width=640,Height=522};
        mapExample.Child=new Viewbox{Child=cv};
        Put(cv,Text("평소  ·  예시 화면",16,white,true),18,13);
        Put(cv,Text(mapSettings[8]==1?"목표와 위험 경고 중심":"주변 전리품과 슬롯머신도 표시",15,green),18,136);
        var radar=new Canvas{Width=424,Height=424};
        Put(radar,new Image{Source=diagram,Width=424,Height=424},0,0);
        OverlayPin(radar,new Point(132,212),mark,false);
        if(mapSettings[8]==0){
            var layer=new Canvas{Width=424,Height=424};
            BuildSlots(layer,false);Put(radar,layer,0,0);
        }
        Put(cv,new Viewbox{Child=radar,Width=126,Height=126},490,49);
        double cw=226*mapSettings[0]/100.0;
        var card=CreateCard();
        card.Width=cw;card.Height=cw*66/392;card.Opacity=mapSettings[4]/100.0;
        ((TextBlock)card.FindName("Time")).Text="09:42";
        ((TextBlock)card.FindName("Action")).Text="아군이 있는 쪽 다리 확인";
        ((TextBlock)card.FindName("Left")).Text="18초 후";
        ((TextBlock)card.FindName("Goal")).Text="다리 버프";
        ((Border)card.FindName("CashBox")).Visibility=Visibility.Collapsed;
        Put(cv,card,mapSettings[1]==1?18:628-cw,mapSettings[1]==0?4:mapSettings[1]==1?62:3);
        var ruleLine=new Border{Height=1,Width=604,Background=rule};
        Put(cv,ruleLine,18,174);
        if(mapSettings[5]==1){
            var demo=new MapShot{Map=diagram,Side=1,Flip=false,AllowRoute=true,Player=new Point(212,211),Orientation=true};
            var box=DetailBox(demo,562,0,true);
            double size=274*mapSettings[2]/100.0;
            double width=size*424/514;
            box.Height=size;box.Width=width;
            double x=mapSettings[3]==0?10:mapSettings[3]==1?(640-width)/2:630-width;
            Put(cv,box,x,347-size*.5);
            double lx=mapSettings[3]==0?324:18;
            Put(cv,Text("Tab 상세 지도",18,white,true),lx,228);
            Put(cv,Text("직전 화면 · 최대 5초",15,grey),lx,262);
            Put(cv,Text("00:18   30초 이내",15,mapSettings[7]==1?gold:grey,true),lx,319);
            Put(cv,Text("01:42   남은 시간",15,mapSettings[7]==1?green:grey,true),lx,352);
            Put(cv,Text("━━   캠프 방향",15,mapSettings[6]==1?green:grey,true),lx,405);
            Put(cv,Text("┄┄   라인 복귀",15,mapSettings[6]==1?B("87C9FF"):grey,true),lx,438);
        }else Put(cv,Text("Tab 상세 꺼짐  ·  평소 안내 카드만 유지해요",18,grey),125,320);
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
    D.Rectangle DetailBounds(D.Rectangle client){
        int h=Math.Min((int)(client.Height*.88),(int)(client.Height*.68*mapSettings[2]/100.0));
        int w=Math.Min(client.Width-16,(int)(h*424.0/514));
        int x=mapSettings[3]==0?client.Left+8:mapSettings[3]==1?client.Left+(client.Width-w)/2:client.Right-w-8;
        return new D.Rectangle(x,client.Top+(client.Height-h)/2,w,h);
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
        ForgetShot();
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
           !ClockMoving||Now-lastCampKey<.55||mapSettings[7]==0)return;
        lastCampKey=Now;
        int i=MapAligned&&client==lastClient&&KnownOrientation&&lootFlip==flipped&&
            lootHits>=2&&Now-lootAt<.8?NearestCamp(lootMe,flipped):-1;
        if(i<0){CampMessage("캠프 중앙에서 다시 시도하세요");return;}
        ToggleCamp(i,clock.Time(Now));
    }
    void MarkDashboardCamp(Point p){
        if(DraftActive||mapSettings[7]==0||MapSuspended)return;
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
    sealed class MapShot {
        public ImageSource Map;
        public D.Rectangle Client;
        public int Generation,Side;
        public double Stamp;
        public bool Flip,Orientation,AllowRoute;
        public Point Player;
        public Point? Pin;
        public string Warning="";
    }
    MapShot lastShot;
    Viewbox tabLayer;
    Canvas campLayer;
    int lastTabAge=-1,lastTabTime=-1,lastMapTick=-1,lastDashboardTick=-1;
    bool previousTab,suppressRoute;
    void ForgetShot(){
        lastShot=null;lastTabAge=lastTabTime=-1;
        if(tabLayer!=null){
            overlayStage.Children.Remove(tabLayer);tabLayer=null;
        }
    }
    void Snapshot(D.Rectangle client){
        // Do not keep another screenshot: reuse only the already-cropped
        // dashboard bitmap, retaining at most one immutable frame.
        if(mapSettings[5]==0||!MapAligned||lastClient!=client||guardVotes<0||Now-goodTime>.8){
            ForgetShot();return;
        }
        bool laneKnown=!tracking||movement.Lane>=0&&Now-movement.LastPlayer<3;
        bool clear=IntelSafe&&laneKnown&&KnownOrientation&&lootHits>=2&&LootFresh(Now)&&
            movement.VisibleHere<2&&MissingHint==""&&clock.Time(Now)>=120;
        string warning=showingRisk?"적 접근 추정 · 파밍 중지":returning>=0?"라인 복귀 확인":
            LowHealth?"체력 부족 · 아군 쪽으로":QuietMap?"교전·부활 중 · 파밍 중지":
            movement.VisibleHere>=2?"내 라인 적 여럿 · 수비 우선":MissingHint;
        lastShot=new MapShot{
            Map=Get<Image>("Radar").Source,Stamp=goodTime,Generation=clock.Generation,Client=client,
            Flip=flipped,Orientation=KnownOrientation,Side=lane,Player=lootMe,AllowRoute=clear,
            Pin=manualPin,Warning=warning
        };
    }
    bool FreshShot(D.Rectangle client,double now,bool entering){
        return lastShot!=null&&lastShot.Map!=null&&lastShot.Map!=diagram&&lastShot.Client==client&&
            lastShot.Generation==clock.Generation&&lastShot.Flip==flipped&&now>=lastShot.Stamp&&
            now-lastShot.Stamp<=(entering?1.1:5)&&hudOn&&!badLayout&&!mapPaused&&mapSettings[5]==1;
    }
    // Select one already-open, friendly-side camp near the lane. This
    // estimates direction, never monster presence, clear time or walkability.
    int RouteCamp(MapShot view,int s,bool demo){
        if(!view.AllowRoute||!view.Orientation||view.Warning!=""||s<120||view.Pin.HasValue||
           view.Player.Y<179||view.Player.Y>311||(!demo&&(mapSettings[6]==0||!IntelSafe||
           rift.Near(s)||objectives.Landing(s)!=""||ShopWindow(s)||s%300>=270||!ClockMoving)))return -1;
        int choice=-1;double best=double.MaxValue;
        for(int i=0;i<jungle.Length;i++){
            var site=jungle[i];
            if(site.Tier>1||s<site.Start||!demo&&(CampCooling(i,s)||mapSettings[7]==1&&campWatch[i].Empty))continue;
            Point spot=site.At(view.Flip);
            double fromHome=(spot-HomeGuards[view.Side]).Length;
            double dist=(spot-view.Player).Length;
            if(spot.Y<222||fromHome>78||dist>85)continue;
            double score=dist+.3*fromHome+site.Tier*15;
            if(score<best){choice=i;best=score;}
        }
        return choice;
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
    static bool MapLabel(Canvas layer,List<Rect> used,Point p,string word,Brush color,int width,bool timer=false){
        var offsets=timer?new[]{new Point(0,-28),new Point(0,9),new Point(31,-9.5),new Point(-31,-9.5),
            new Point(-17,-28),new Point(17,-28),new Point(-17,9),new Point(17,9),
            new Point(-27,-28),new Point(27,-28),new Point(-27,9),new Point(27,9),
            new Point(-31,-28),new Point(31,-28),new Point(-31,9),new Point(31,9),
            new Point(0,-41),new Point(0,22)}:
            new[]{new Point(0,-28),new Point(0,9),new Point(0,-9)};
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
    void CampLabels(Canvas layer,List<Rect> used,int s,bool flip,bool detail){
        if(!campDue.Any(t=>t>s))return;
        // Dark labels must not cover other native icons in the next capture.
        var avoid=new List<Rect>(used);
        foreach(var location in jungle.Select(j=>j.At(flip)).Concat(
            Enumerable.Range(0,slotSites.Length).Select(i=>SoloPosition(i,flip))))
            avoid.Add(new Rect(location.X-6,location.Y-6,12,12));
        int remaining=detail?8:mapSettings[8]==1?1:3;
        var recorded=Enumerable.Range(0,jungle.Length).Where(i=>CampCooling(i,s))
            .OrderBy(i=>estimatedCamp[i]).ThenByDescending(i=>s-campDue[i]+jungle[i].Cooldown<12)
            .ThenBy(i=>campDue[i]);
        foreach(int i in recorded){
            var spot=jungle[i].At(flip);
            Brush color=campDue[i]-s<=30?gold:green;
            if(!MapLabel(layer,avoid,spot,Stamp(campDue[i]-s),color,43,true))continue;
            used.Add(avoid[avoid.Count-1]);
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
        bool clear=!DraftActive&&!MapSuspended&&IntelSafe&&mapSettings[7]==1&&
            (clock.Manual||clock.Synced)&&(!MapLive||KnownOrientation&&guardVotes>=0);
        int key=clear?2*s+(flipped?1:0):-2;
        if(key!=lastDashboardTick){
            lastDashboardTick=key;
            var layer=Get<Canvas>("CampSites");layer.Children.Clear();
            if(clear)CampLabels(layer,new List<Rect>(),s,flipped,true);
        }
        if(!DraftActive&&IntelSafe&&Now<campUntil)Txt("SlotStatus").Text=campMessage;
    }
    void PaintCamps(int s,bool aligned){
        bool clear=aligned&&IntelSafe&&mapSettings[7]==1&&KnownOrientation&&guardVotes>=0&&ClockReady;
        int key=clear?4*s+2*mapSettings[8]+(flipped?1:0):-2;
        if(lastMapTick!=key){
            lastMapTick=key;campLayer.Children.Clear();
            if(clear)CampLabels(campLayer,new List<Rect>(),s,flipped,false);
        }
        if(IntelSafe&&ClockReady&&Now<campUntil){
            var feedback=(TextBlock)liveCard.FindName("Action");
            feedback.Text=campMessage;feedback.Foreground=green;
        }
    }
    Viewbox DetailBox(MapShot view,int s,int age,bool demo){
        var root=new StackPanel{Width=424,Height=514,Background=B("F30E1B1D")};
        var top=Row(110,-1);
        top.Height=39;
        Add(top,Text("   "+Stamp(s),19,green,true),0);
        var header=Text(demo?"예시 지도":"Tab 직전 정지 화면  ·  "+(age<1?"1초 미만":age+"초")+" 전",15,gold,true);
        header.HorizontalAlignment=HorizontalAlignment.Right;header.Margin=new Thickness(0,0,14,0);
        Add(top,header,1);root.Children.Add(top);
        var layer=new Canvas{Width=424,Height=424,ClipToBounds=true,Background=B("101B1E")};
        Put(layer,new Image{Source=view.Map,Width=424,Height=424,Stretch=Stretch.Fill},0,0);
        root.Children.Add(layer);
        var used=new List<Rect>();
        var blue=B("87C9FF");
        bool show=demo||(!hidePins&&!suppressRoute&&IntelSafe);
        bool detail=show&&view.Warning==""&&view.Orientation;
        int route=detail&&mapSettings[6]==1?RouteCamp(view,s,demo):-1;
        string status=view.Warning!=""?view.Warning:!show?"위치 안내 숨김":!view.Orientation?"방향 미확인 · 표식 숨김":"직전 위치 · 현재 지도에서 다시 확인";
        string note="현재 게임 화면의 위험 표시를 우선하세요";
        if(detail){
            if(view.Pin.HasValue){
                Point p=view.Pin.Value;Ring(layer,p.X,p.Y,11,green,2);status="내가 찍은 핀";
            }else if(route>=0){
                var spot=jungle[route].At(view.Flip);
                var home=HomeGuards[view.Side];
                Leg(layer,view.Player,spot,green,false);Leg(layer,spot,home,blue,true);
                Ring(layer,spot.X,spot.Y,10,green,2.4);
                Ring(layer,home.X,home.Y,7,blue,2);
                MapLabel(layer,used,spot,jungle[route].Label+" 후보",green,80);
                MapLabel(layer,used,home,"복귀",blue,40);
                status="병사를 밀었다면  ·  "+jungle[route].Label+" 캠프 → 라인";
                note="초록 이동 · 파랑 복귀   |   실제 몬스터와 길 확인";
            }
            if(mapSettings[7]==1){
                if(demo){
                    MapLabel(layer,used,jungle[15].At(false),"옥상 · 00:18",gold,84);
                    MapLabel(layer,used,jungle[9].At(false),"아래 · 01:42",green,84);
                }else CampLabels(layer,used,s,view.Flip,true);
            }
            if(!demo&&SlotsEnabled){
                foreach(int i in Enumerable.Range(0,slotSites.Length).Where(i=>slotDue[i]>s).OrderBy(i=>slotDue[i]).Take(3)){
                    var p=SoloPosition(i,view.Flip);
                    MapLabel(layer,used,p,(EstimatedSlot(i)?"약 ":"슬롯 ")+Stamp(slotDue[i]-s),slotColor,70);
                }
            }
            if(mapSettings[7]==1&&!demo){
                int shown=0;
                foreach(var site in jungle.Where(a=>a.Floor!=""&&s>=a.Start).OrderBy(a=>(a.At(view.Flip)-view.Player).Length)){
                    if(shown>=3)break;
                    Point p=site.At(view.Flip);
                    if(MapLabel(layer,used,p,site.Floor,grey,36)){
                        Ring(layer,p.X,p.Y,5,grey,1.4);shown++;
                    }
                }
            }
        }
        foreach(string line in new[]{status,note}){
            var t=Text(line,line==status?16:14,line==status?(view.Warning!=""?danger:green):grey,line==status);
            t.Height=24;t.TextAlignment=TextAlignment.Center;t.TextTrimming=TextTrimming.CharacterEllipsis;
            root.Children.Add(t);
        }
        return new Viewbox{Child=root,Opacity=mapSettings[4]/100.0,IsHitTestVisible=false};
    }
    bool ShowTab(D.Rectangle client,double scale){
        bool entering=!previousTab;previousTab=true;
        int s=clock.Time(Now);
        if(!FreshShot(client,Now,entering)){ForgetShot();return false;}
        int age=(int)(Now-lastShot.Stamp);
        bool unsafeNow=!IntelSafe;
        if(suppressRoute!=unsafeNow){suppressRoute=unsafeNow;lastTabAge=-1;}
        if(tabLayer==null||lastTabAge!=age||lastTabTime!=s){
            if(tabLayer!=null)overlayStage.Children.Remove(tabLayer);
            tabLayer=DetailBox(lastShot,s,age,false);
            overlayStage.Children.Add(tabLayer);
            lastTabAge=age;lastTabTime=s;
        }
        var rect=DetailBounds(client);
        overlayMap.Visibility=liveCard.Visibility=buildStrip.Visibility=Visibility.Collapsed;
        overlayStage.Width=rect.Width;overlayStage.Height=rect.Height;
        PositionPart(tabLayer,rect,rect);
        overlay.Width=rect.Width/scale;overlay.Height=rect.Height/scale;
        overlay.Left=rect.X/scale;overlay.Top=rect.Y/scale;
        return true;
    }
 }
}
