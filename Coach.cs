using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Path=System.Windows.Shapes.Path;

[assembly: AssemblyTitle("데드락 코치")]
[assembly: AssemblyDescription("일반전 · 랭크전 · 길거리 난투 도우미")]
[assembly: AssemblyProduct("데드락 코치")]
[assembly: AssemblyVersion("1.14.10.0")]

namespace LaneCoach {
 partial class Coach {
    Window win;
    IntPtr hwnd;
    bool mini,large,busy,sound,closing,hotPlay,hotMini;
    Point? smallPt;
    Forms.Screen display;
    Rect normal;
    DispatcherTimer tick;
    double nextSample=0;
    MatchClock clock=new MatchClock();
    Stopwatch watch=Stopwatch.StartNew();
    double Now{get{return watch.Elapsed.TotalSeconds;}}
    int last=-1, lastRing=-1;
    T Get<T>(string id) where T:class {return win.FindName(id) as T;}
    TextBlock Txt(string s){return Get<TextBlock>(s);}
    Button Btn(string s){return Get<Button>(s);}
    void Bind(string id,Action action){Btn(id).Click+=delegate{action();};}
    static Brush B(string s){var b=(SolidColorBrush)new BrushConverter().ConvertFromString("#"+s);b.Freeze();return b;}
    static readonly Brush green=B("8AE6C2"),gold=B("F5C583"),grey=B("B4C6C5"),rule=B("2A383B");
    static string Stamp(int time){return Playbook.Stamp(time);}
    static TextBlock Text(string s,int size,Brush b,bool bold=false){
        return new TextBlock{Text=s,FontSize=size,Foreground=b,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
    }
    static void Add(Grid g,FrameworkElement el,int col){Grid.SetColumn(el,col);g.Children.Add(el);}
    static Grid Row(params double[] widths){
        var g=new Grid();
        foreach(var w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?new GridLength(1,GridUnitType.Star):new GridLength(w)});
        return g;
    }
    static Border Glyph(string key) {
        string path,color;
        switch(key) {
          case "soul":color="9EDBC9";path="M12 1 L21 12 12 23 3 12Z M12 7 L15 12 12 17 9 12Z";break;
          case "camp":color="F7C785";path="M1 20 L10 4 19 20Z M13 10 L16 6 23 20 19 20 M7 20 L10 14 13 20";break;
          case "heal":color="A3E997";path="M8 2 H16 V8 H22 V16 H16 V22 H8 V16 H2 V8 H8Z";break;
          case "box":color="F1BC82";path="M2 6 L12 1 22 6 V18 L12 23 2 18Z M2 6 L12 11 22 6 M12 11 V23 M7 3.5 L17 8.5";break;
          case "tower":color="8EC7EE";path="M2 2 H6 V6 H10 V2 H14 V6 H18 V2 H22 V10 L19 12 V22 H5 V12 L2 10Z M10 22 V17 Q12 13 14 17 V22";break;
          case "route":color="8EC7EE";path="M2 6 A3 3 0 1 1 8 6 A3 3 0 1 1 2 6 M8 6 H17 Q23 6 23 12 Q23 18 17 18 H3 M8 13 L3 18 8 23";break;
          case "bolt":color="F4CC7F";path="M14 1 L3 14 10 14 8 23 21 9 14 9Z";break;
          default:color="C7A8EB";path="M7 2 H17 L15 6 C15 10 21 10 20 14 Q19 19 14 20 L16 22 H8 L10 20 Q5 19 4 14 C3 10 9 10 9 6 Z M9 6 H15 M5 12 H19";break;
        }
        var p=new Path{Data=Geometry.Parse(path),Stroke=B(color),StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round,Width=25,Height=25,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        return new Border{Width=43,Height=43,CornerRadius=new CornerRadius(11),HorizontalAlignment=HorizontalAlignment.Left,Background=B("16"+color),Child=p};
    }
    TextBlock[] countdown=new TextBlock[3];
    int currentGoal=-1;
    void ShowRow(Goal item,int i) {
        Grid row=Row(60,83,-1,88);
        row.Height=67;
        Add(row,Glyph(item.Icon),0);
        var label=Text(Stamp(item.Time),21,i==0?green:grey,true);
        label.FontFamily=new FontFamily("Bahnschrift"); Add(row,label,1);
        var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        lines.Children.Add(Text(item.Label,17,B("F2F1E9"),true));
        var note=Text(item.Note,13,grey);note.Margin=new Thickness(0,3,0,0);
        lines.Children.Add(note);
        Add(row,lines,2);
        var c=countdown[i]=Text("",16,i==0?green:grey,true);
        c.HorizontalAlignment=HorizontalAlignment.Right;
        Add(row,c,3);
        Get<StackPanel>("Upcoming").Children.Add(new Border{Child=row,BorderBrush=rule,BorderThickness=new Thickness(0,i>0?1:0,0,0)});
    }
    void MakeSchedule() {
        int t=clock.Time(Now);
        var list=Get<StackPanel>("FullList");list.Children.Clear();
        Goal active=Playbook.Goals.Last(z=>z.Time<=Math.Min(t,2100));
        foreach(Goal z in Playbook.Goals.Where(z=>z.Time<=2100)){
            var r=Row(74,210,-1);
            r.Height=55;
            Add(r,Text(Stamp(z.Time),16,z==active?green:gold,true),0);
            Add(r,Text(z.Label,16,B("F5F1E7"),true),1);
            var note=Text(z.Note,14,grey);note.TextWrapping=TextWrapping.Wrap;Add(r,note,2);
            if(z==active) r.Background=B("1B3430");
            list.Children.Add(new Border{Child=r,BorderBrush=rule,BorderThickness=new Thickness(0,1,0,0)});
        }
        Get<ScrollViewer>("Scroll").ScrollToVerticalOffset(Math.Max(0,Playbook.Goals.IndexOf(active)-2)*56);
    }
    void Render(bool force=false){
        double now=Now;
        var s=clock.Time(now);
        RefreshHeroBadge(now);
        PaintMode();
        if(DraftActive)return;
        string state,hint;
        bool lost=clock.Lost(now);
        bool paused=clock.Manual?!clock.Running:(clock.Synced&&(clock.Paused||lost));
        bool running=clock.Manual?clock.Running:clock.Synced&&!paused;
        if(clock.Manual){
            state=paused?"수동 일시 정지":"수동 타이머";
            hint="시계는 직접 맞추고 지도와 잔액은 설정에 따라 읽어요.";
        }else if(lost){
            state=clock.Reconnecting?"경기 시간 다시 확인 중":clock.Game?"시계 인식 중단":"다른 창 사용 중 · 시간 고정";
            hint=clock.Game?"상단 시계를 연속으로 확인한 뒤 경기 시간에 맞춰요.":"데드락으로 돌아가면 게임 시계를 다시 읽어요.";
        }else if(clock.Synced){
            state=clock.Paused?"게임 시계 멈춤":"게임 시계 연결됨";
            hint="상단 시계와 자동으로 맞추고 있어요.";
        }else{
            state=clock.Game?"시계 확인 중":"게임 연결 대기 중";
            hint=clock.Game?"경기 시계가 움직이면 연결돼요. 안 되면 수동으로 맞추세요.":
                showOnGame?"데드락에서 시계가 연결되면 게임 위에 목표와 상대법을 안내해요.":"데드락을 열면 상단의 경기 시계를 자동으로 읽어요.";
        }
        if(Txt("Status").Text!=state||force){
            Txt("Status").Text=Txt("SmStatus").Text=state;
            Txt("Hint").Text=hint;
            Get<System.Windows.Shapes.Ellipse>("Led").Fill=running?green:gold;
            Txt("PlayIcon").Text=running?"\uE769":"\uE768";
            Btn("SmPlay").Content=Txt("PlayIcon").Text;
            Txt("PlayLabel").Text=running?"일시 정지":clock.Manual?"계속하기":clock.Synced?"수동 계속":"수동 시작";
            Btn("Auto").Visibility=clock.Manual?Visibility.Visible:Visibility.Collapsed;
        }
        if(!force && last==s){PaintHud(s);PregameHint();return;}
        var tip=Playbook.Now(s);
        Txt("Clock").Text=Txt("SmTime").Text=Stamp(s);
        Txt("Stage").Text=Playbook.Phase(s);
        Txt("MainTip").Text=Txt("SmTip").Text=tip.Title;
        Txt("Detail").Text=tip.Detail;
        Txt("Ahead").Text=tip.Up;
        Txt("Behind").Text=tip.Down;
        int idx=Playbook.Goals.FindIndex(z=>z.Time>s);
        if(idx!=currentGoal){
            currentGoal=idx;
            Get<StackPanel>("Upcoming").Children.Clear();
            for(int i=0;i<3;i++)ShowRow(Playbook.Goals[idx+i],i);
        }
        Goal next=Playbook.Goals[idx];
        int prev=Playbook.Goals[idx-1].Time,remain=next.Time-s;
        Get<Border>("Fill").Width=1002.0*(s-prev)/(next.Time-prev);
        for(int i=0;i<3;i++){
            int d=Playbook.Goals[idx+i].Time-s;
            countdown[i].Text=d<60?(d+"초 후"):Stamp(d)+" 후";
            countdown[i].Foreground=i==0?(d<=30?gold:green):grey;
        }
        Txt("SmNext").Text=String.Format("{0}  ·  {1}",countdown[0].Text,next.Label);
        if(sound&&running&&s>last && s-last<=3){
            int target=s+30;
            foreach(var goal in Playbook.Goals.Where(x=>x.Time<=target && x.Time>last+30 && x.Time!=lastRing)){
                if(goal.Time==120||goal.Time==180||goal.Time==480||goal.Time==1080||goal.Time%300==0){
                    lastRing=goal.Time; Chime();
                }
            }
        }
        last=s;PaintHud(s);PregameHint();
    }
    static void Chime(){
        ThreadPool.QueueUserWorkItem(delegate{
            try{
                using(var mem=new MemoryStream())using(var wr=new BinaryWriter(mem)){
                    const int rate=22050,n=11025;
                    wr.Write(0x46464952);wr.Write(36+n*2);wr.Write(0x45564157);wr.Write(0x20746D66);
                    wr.Write(16);wr.Write((short)1);wr.Write((short)1);wr.Write(rate);wr.Write(rate*2);
                    wr.Write((short)2);wr.Write((short)16);wr.Write(0x61746164);wr.Write(n*2);
                    for(int i=0;i<n;i++){
                        double t=(double)i/rate;
                        double a=Math.Sin(2*Math.PI*659*t)*Math.Exp(-10*t)*Math.Min(1,t*150);
                        double b=t>.105?Math.Sin(2*Math.PI*988*(t-.105))*Math.Exp(-11*(t-.105))*Math.Min(1,(t-.105)*150):0;
                        wr.Write((short)((a+b)*5100));
                    }
                    mem.Position=0;
                    using(var p=new System.Media.SoundPlayer(mem))p.PlaySync();
                }
            }catch(Exception){}
        });
    }
    void ToggleBell(){
        sound=!sound;Btn("Bell").Content=sound?"\uEA8F":"\uE7ED";
        Btn("Bell").Foreground=sound?green:grey;
        Btn("Bell").ToolTip=sound?"로밍·복귀 경고와 주요 목표 알림음 켜짐 · 눌러서 끄기":"로밍·복귀 경고와 주요 목표 알림음 꺼짐 · 눌러서 켜기";
        if(sound)Chime();
    }
    bool foreground;
    void Update(){
        System.Drawing.Rectangle client;
        bool active=GameClock.ActiveClient(out client);
        double then=Now;
        if(clock.SetFocused(active,then))nextSample=0;
        if(foreground!=active){
            if(active)TrackGame(GameClock.GameHandle());
            BreakWindowReads(active);
            RememberCounterCash(active,then);
            if(!active)awayAt=then;
            foreground=active;nextSample=nextFrame=0;
            framesVersion++;goodTime=-100;movement=new Movement();directionVotes=0;
            InvalidateWallet();ClearShop();rift.ClearCandidate();ClearVitals();ClearLoot(active);ClearGuidance();
        }
        if(active)SelectResolution(client.Size);
        CheckMapMode(active);
        PollMode(active,then);
        UpdateHero(active,then);
        PollTopBar(active,then,client);
        UpdateDraft(active,client,then);
        UpdateInvestment(active,client,then);
        if(DraftActive){
            EventKeys(false);SlotHotkey(false);CampKey(false);HideOverlay();BuildHotkey(false);
            RefreshHeroBadge(then);PaintMode();return;
        }
        Render();
        EventKeys(active&&!Blocking);
        SlotHotkey(active&&ClockReady&&last>=480&&!Blocking&&SlotsEnabled&&
            !showingRisk&&returning<0&&!LowHealth&&!MapSuspended&&!Respawning);
        CampKey(active&&hudOn&&!Blocking&&ClockMoving&&CampTimersEnabled&&!MapSuspended&&last>=120);
        UpdateOverlay(active,client);
        if(!active)return;
        PollAutoEvents(then);PollCombat(then);PollShopIntel(then);
        PollVitals(then);PollWallet(then);
        PollShop(then);PollRift(then);
        if(then>=nextFrame&&!frameBusy)UpdateHud(then);
        if(clock.Manual||busy||then<nextSample)return;
        nextSample=then+(clock.Reconnecting?.53:.84);
        busy=true;int gen=clock.Generation,areaVersion=profileVersion;
        ThreadPool.QueueUserWorkItem(delegate{
            bool game;
            int result=GameClock.Sample(out game);
            if(!closing) win.Dispatcher.BeginInvoke(new Action(delegate{
                busy=false;
                if(gen!=clock.Generation||areaVersion!=profileVersion)return;
                int before=clock.Time(Now);
                bool firstLock=!clock.Synced;
                clock.Observe(result,then,game,Now);
                if(firstLock&&clock.Synced){
                    nextFrame=0;
                    if(clock.Time(Now)<20&&CurrentHero!=null)heroScanBoostUntil=Now+18;
                }
                if(before>clock.Time(Now)+60){ResetMatchData();ResetAutoMode();}
                Render();
            }));
        });
    }
    bool Blocking{get{return Get<Grid>("Modal").Visibility==Visibility.Visible;}}
    void Modal(string name,string title,bool focus=true){
        // Keep the search field in place while the number of matching heroes changes.
        var card=Get<Border>("ModalCard");
        card.Width=name=="BuildPane"||name=="BrokerPane"||name=="DraftPane"?1460:
            name=="MapLayoutPane"||name=="PatchPane"?1168:name=="CounterPane"||name=="RolesPane"?1338:740;
        card.VerticalAlignment=name=="BuildPane"?VerticalAlignment.Top:VerticalAlignment.Center;
        card.Margin=name=="BuildPane"?new Thickness(0,22,0,0):new Thickness(0);
        Get<Grid>("Modal").Visibility=Visibility.Visible;
        Txt("ModalTitle").Text=title;
        Btn("PrefHero").Visibility=name=="BuildPane"?Visibility.Visible:Visibility.Collapsed;
        foreach(string p in new[]{"RolesPane","LanePickPane","ModePane","TablePane","InfoPane","SetPane","HudPane","MoneyPane","ShopPane","ToolsPane","GuidePane","BuildPane","BrokerPane","MapLayoutPane","DraftPane","PatchPane","CounterPane","FirstPane","OverlayPane"})
           Get<StackPanel>(p).Visibility=name==p?Visibility.Visible:Visibility.Collapsed;
        if(focus)Btn("Dismiss").Focus();
    }
    void ClosePanel(){
        Get<Grid>("Modal").Visibility=Visibility.Collapsed;
        if(boardOpen&&DraftActive)PaintDraft();
        if(!foreground)Keyboard.ClearFocus();
    }
    void Choose(){
        Modal("SetPane","경기 시간 맞추기");
        Txt("Err").Text="분과 초를 04:30 또는 430처럼 입력하세요.";
        var e=Get<TextBox>("Entry");e.Text=Stamp(clock.Time(Now));e.Focus();e.SelectAll();
    }
    static int ReadTime(string s){
        s=s.Trim().Replace('：',':');
        if(System.Text.RegularExpressions.Regex.IsMatch(s,@"^[0-9]{3,4}$"))s=s.Insert(s.Length-2,":");
        string[] parts=s.Split(':');int m,n;
        if(parts.Length!=2 || !int.TryParse(parts[0],out m)||!int.TryParse(parts[1],out n)||m<0||m>99||n<0||n>=60)return -1;
        return m*60+n;
    }
    void Commit(bool play){
        int s=ReadTime(Get<TextBox>("Entry").Text);
        if(s<0){Txt("Err").Text="00:00에서 99:59 사이로 입력해 주세요.";return;}
        clock.Set(s,play,Now);ClosePanel();Render(true);
    }
    void Shift(int delta) {
        bool run=clock.Manual?clock.Running:(clock.Synced&&!clock.Lost(Now)&&!clock.Paused);
        clock.Set(clock.Time(Now)+delta,run,Now);Render(true);
    }
    void Toggle(){
        if(Blocking||DraftActive) return;
        clock.Toggle(Now);Render(true);
    }
    void ResetMatchData(){
        ResetHud();ResetSlots();ResetBroker();ResetCounters();ResetLanePicks();ResetDraft();ResetMapLayoutMatch();ResetTools();
        rift.Reset();lastRing=last=-1;nextSample=0;
    }
    void Reset(){clock.Reset();ResetMatchData();ResetAutoMode();Render(true);}
    double Scale{get{var src=HwndSource.FromHwnd(hwnd);return src!=null&&src.CompositionTarget!=null?src.CompositionTarget.TransformToDevice.M11:1.0;}}
    Forms.Screen Current {get{return Forms.Screen.FromHandle(hwnd);}}
    void Place(Forms.Screen screen,bool expand) {
        display=screen;
        var area=screen.WorkingArea;
        double sc=Scale,w=area.Width/sc,h=area.Height/sc;
        double scale=Math.Min(w/1888,h/944);
        if(!expand)scale=Math.Min(1.15,scale*.975);
        win.Width=1888*scale;win.Height=944*scale;
        win.Left=area.Left/sc+(w-win.Width)/2;
        win.Top=area.Top/sc+(h-win.Height)/2;
        large=expand;Btn("Max").Content=expand?"\uE923":"\uE922";
        Btn("Max").ToolTip=expand?"기본 크기로":"크게 보기";
    }
    void Move(){
        var screens=Forms.Screen.AllScreens;
        int idx=Array.FindIndex(screens,x=>x.DeviceName==Current.DeviceName);
        Place(screens[(idx+1)%screens.Length],large);
    }
    void Mini(){SwitchMini(true);}
    void SwitchMini(bool restore){
        if(Blocking)return;
        HideOverlay();
        if(restore&&win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;
        mini=!mini;
        Get<Viewbox>("Dashboard").Visibility=mini?Visibility.Collapsed:Visibility.Visible;
        Get<Grid>("Small").Visibility=mini?Visibility.Visible:Visibility.Collapsed;
        win.Topmost=mini;
        if(mini){
           display=Current;normal=new Rect(win.Left,win.Top,win.Width,win.Height);
           win.Width=406;win.Height=118;
           var rect=Forms.Screen.PrimaryScreen.WorkingArea;
           win.Left=smallPt.HasValue?smallPt.Value.X:rect.Left/Scale+18;
           win.Top=smallPt.HasValue?smallPt.Value.Y:rect.Top/Scale+rect.Height/Scale*.25;
        }else{
           smallPt=new Point(win.Left,win.Top);
           if(!Forms.Screen.AllScreens.Any(x=>x.DeviceName==display.DeviceName)){Place(Forms.Screen.PrimaryScreen,false);return;}
           win.Left=normal.Left;win.Top=normal.Top;win.Width=normal.Width;win.Height=normal.Height;
        }
    }
    void Drag(object o,MouseButtonEventArgs e) {
        if(e.ChangedButton!=MouseButton.Left || e.ButtonState!=MouseButtonState.Pressed)return;
        if(!mini&&e.ClickCount>1){Place(Current,!large);return;}
        try{win.DragMove();}catch(InvalidOperationException){}
    }
    IntPtr Handle(IntPtr ptr,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
        if(msg==0x0312){
            if(wp.ToInt32()==81)Toggle();
            if(wp.ToInt32()==82)Mini();
            if(wp.ToInt32()==83&&!Blocking)ChangeOverlay(!showOnGame);
            if(wp.ToInt32()==84&&!Blocking&&!DraftActive)MarkRift(true);
            if(wp.ToInt32()==85&&hotSlot&&!Blocking)MarkNearbySlot();
            if(wp.ToInt32()==86&&hotBuild&&!Blocking)CopyCurrentBuild();
            if(wp.ToInt32()==87&&hotCamp&&!Blocking)MarkNearestCamp();
            if(wp.ToInt32()>=91&&wp.ToInt32()<=95)GameEvent(wp.ToInt32()-90);
            handled=true;
        }
        return IntPtr.Zero;
    }
    void Init(bool live){
        using(Stream xml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))win=(Window)XamlReader.Load(xml);
        Get<Border>("Sky").Background=new Night().Create();
        Txt("UpdateLabel").Text=Updater.Label;
        InitHud();
        InitShop();InitPlan();InitShopIntel();InitTools();InitGuide();InitBuilds();
        InitBroker();InitStats();InitBrokerTiming();
        Bind("Rift",MarkRift);
        InitOverlaySetting();
        InitCounterCoach();InitLanePanel();InitRoleOverview();InitPatchNotes();InitMapLayout();InitDraft();InitMode();
        Get<Grid>("TitleBar").MouseLeftButtonDown+=Drag;
        Get<Grid>("Small").MouseLeftButtonDown+=Drag;
        Bind("MiniBtn",Mini);Bind("Back",Mini);Bind("SmPlay",Toggle);
        Bind("Min",()=>win.WindowState=WindowState.Minimized);
        Bind("Max",()=>Place(Current,!large));Bind("Quit",win.Close);
        Bind("Bell",ToggleBell);Bind("MoveBtn",Move);
        Bind("Reset",Reset);Bind("Auto",()=>{clock.Reset();nextSample=0;Render(true);});Bind("Play",Toggle);
        Bind("Less",()=>Shift(-5));Bind("More",()=>Shift(5));Bind("SetBtn",Choose);
        Bind("SetPlay",()=>Commit(true));Bind("SetPause",()=>Commit(false));
        Bind("Schedule",()=>{Modal("TablePane","일반전 시간표"); MakeSchedule();});
        Bind("Help",()=>Modal("InfoPane","데드락 코치 사용법"));Bind("Dismiss",ClosePanel);
        win.PreviewKeyDown+=delegate(object o,KeyEventArgs e){
            if(Blocking && e.Key==Key.Escape){ClosePanel();e.Handled=true;}
            else if(!Blocking&&!mini&&e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){OpenBuilds();e.Handled=true;}
            else if(Blocking&&e.Key==Key.Enter&&Get<TextBox>("Entry").IsKeyboardFocusWithin){Commit(true);e.Handled=true;}
            else if(Blocking&&e.Key==Key.Enter&&Get<TextBox>("CashEntry").IsKeyboardFocusWithin){SetCash();e.Handled=true;}
            else if(mini&&e.Key==Key.Escape){Mini();e.Handled=true;}
        };
        win.SourceInitialized+=delegate{
            hwnd=new WindowInteropHelper(win).Handle;
            var screens=Forms.Screen.AllScreens;
            Btn("MoveBtn").IsEnabled=screens.Length>1;
            if(!live)return;
            Place(screens.FirstOrDefault(x=>!x.Primary)??Forms.Screen.PrimaryScreen,false);
            HwndSource.FromHwnd(hwnd).AddHook(Handle);
            hotPlay=GameClock.RegisterHotKey(hwnd,81,0x4002,0x77);
            hotMini=GameClock.RegisterHotKey(hwnd,82,0x4002,0x78);
            hotOverlay=GameClock.RegisterHotKey(hwnd,83,0x4002,0x79);
            hotRift=GameClock.RegisterHotKey(hwnd,84,0x4002,0x76);
            if(!hotRift)Txt("KeyNotice").Text+="Ctrl+F7 사용 중 · 균열 버튼을 사용하세요. ";
            if(!hotOverlay){
                Get<FrameworkElement>("OverlaySwitch").ToolTip="게임 미니맵 위에 안내 켜기 또는 끄기";
                Txt("KeyNotice").Text+="Ctrl+F10 사용 중 · 상단 ‘게임 위에 표시’를 사용하세요. ";
            }
            if(!hotPlay){Txt("PlayKey").Visibility=Visibility.Collapsed;Txt("KeyNotice").Text+="Ctrl+F8 사용 중 · 수동 시작 버튼을 사용하세요. ";}
            if(!hotMini){Btn("MiniBtn").ToolTip="미니 창으로 전환";Txt("KeyNotice").Text+="Ctrl+F9 사용 중 · 미니 창 버튼을 사용하세요.";}
        };
        win.Closed+=delegate{
            closing=true;
            if(tick!=null)tick.Stop();
            if(hotPlay)GameClock.UnregisterHotKey(hwnd,81);
            if(hotMini)GameClock.UnregisterHotKey(hwnd,82);
            if(hotOverlay)GameClock.UnregisterHotKey(hwnd,83);
            if(hotRift)GameClock.UnregisterHotKey(hwnd,84);
            SlotHotkey(false);EventKeys(false);BuildHotkey(false);
            if(draftOverlay!=null)draftOverlay.Close();
            if(investmentWindow!=null)investmentWindow.Close();
            if(overlay!=null)overlay.Close();
        };
        Render(true);
        if(live){
            tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
            tick.Tick+=delegate{Update();};tick.Start();
        }
    }
    [STAThread] public static void Main(){
        var app=new Application();
        var coach=new Coach();
#if TEST
        coach.Test();
#else
        using(var one=new Mutex(false,@"Local\LaneCoach_Deadlock_v1")){
            if(!Updater.Own(one)){MessageBox.Show("데드락 코치가 이미 열려 있어요. 작업 표시줄 또는 보조 화면을 확인하세요.","데드락 코치");return;}
            string[] args=Environment.GetCommandLineArgs().Skip(1).ToArray();
            string incoming=Updater.Incoming(args);
            if(incoming!=null) Updater.Status="자동 업데이트 완료";
            else if(args.Contains("--skip-update"))Updater.Status="업데이트 확인 생략";
            else if(Updater.TryUpgrade(one))return;
            try {
                coach.Init(true);
                if(incoming!=null)coach.win.ContentRendered+=delegate{Updater.Ready(incoming);};
                app.Run(coach.win);
            }
            catch(Exception e){
                if(incoming!=null){Environment.ExitCode=1;return;}
                MessageBox.Show("코치를 열 수 없어요.\n"+e.GetBaseException().Message,"데드락 코치");
            }
        }
#endif
    }
 }
}

