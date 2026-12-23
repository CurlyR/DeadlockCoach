using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using D=System.Drawing;
using Forms=System.Windows.Forms;
using Shape=System.Windows.Shapes.Path;

namespace LaneCoach {
 static partial class GameClock {
    // Recheck focus even during a manual clock or while the OCR worker is busy.
    public static bool ActiveClient(out D.Rectangle area) {
        area=D.Rectangle.Empty;
        IntPtr old=IntPtr.Zero;
        try {
            var game=ForegroundGame();
            if(game==IntPtr.Zero)return false;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point pos=new Point();
            if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref pos)||rc.R<600||rc.B<400)return false;
            area=new D.Rectangle(pos.X,pos.Y,rc.R,rc.B);
            return GetForegroundWindow()==game;
        }catch(Exception){return false;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }

 struct OverlayLayout {
    public D.Rectangle Map,Card,Bounds;
    public OverlayLayout(D.Rectangle client,Region region) {
        int h=client.Height;
        // Same crop and rounding as GameClock.Frame, in physical desktop pixels.
        int side=(int)Math.Round(h*.49);
        Map=region.Box(h);
        Map.Offset(client.Right-side,client.Bottom-side);
        int w=Math.Min(client.Width-12,Math.Max(314,(int)Math.Round(h*392.0/1080)));
        int height=(int)Math.Round(w*66.0/392);
        int x=Math.Max(client.Left+6,Math.Min(client.Right-w-6,Map.Left+(Map.Width-w)/2));
        Card=new D.Rectangle(x,Map.Top-height-Math.Max(4,h/160),w,height);
        Bounds=D.Rectangle.Union(Map,Card);
    }
 }

 partial class Coach {
    bool showOnGame,hotOverlay;
    string overlaySettingFile;
    Window overlay;
    Canvas overlayStage,overlayPins,overlaySlots,overlayLoot,overlayIntel;
    Viewbox liveCard,previewCard,overlayMap;
    Border buildStrip;
    TextBlock buildStripText;
    D.Rectangle lastClient;
    Point[] drawnTargets;
    bool drewRisk,drewPin;
    Point lastThreat;
    static readonly Brush
        mark=B("FFD699"), danger=B("FF9387"), clockBadge=B("21463F"),
        dangerBadge=B("69352D"), mutedBadge=B("324146"), ink=B("EB081417"),
        white=B("F6F8F1");
    const int ExStyle=-20, TransparentToolWindow=0x20|0x80|0x08000000;
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
    static extern int WindowFlags(IntPtr window,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW")]
    static extern int SetWindowFlags(IntPtr window,int index,int value);

    static bool ReadOverlaySetting(string file,int screens){
        try{
            if(File.Exists(file)&&new FileInfo(file).Length<=16){
                string value=File.ReadAllText(file).Trim();
                if(value=="on"||value=="off")return value=="on";
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return screens==1;
    }
    void InitOverlaySetting(){
#if !TEST
        overlaySettingFile=Path.Combine(profileFolder,"overlay.txt");
#endif
        int screens=Forms.Screen.AllScreens.Length;
        Btn("MoveBtn").Visibility=screens>1?Visibility.Visible:Visibility.Collapsed;
        SetOverlay(ReadOverlaySetting(overlaySettingFile,screens));
        var toggle=Get<ToggleButton>("OverlaySwitch");
        toggle.Click+=delegate{ChangeOverlay(toggle.IsChecked==true);};
        Bind("PreviewOverlay",PreviewOverlay);
    }
    void SetOverlay(bool enabled){
        showOnGame=enabled;
        Get<ToggleButton>("OverlaySwitch").IsChecked=enabled;
        if(!enabled){HideOverlay();HideDraftLayer();}
    }
    void ChangeOverlay(bool enabled){
        SetOverlay(enabled);
        if(overlaySettingFile!=null){
            bool saved=false;
            string tmp=null;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(overlaySettingFile));
                tmp=overlaySettingFile+"."+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllText(tmp,enabled?"on":"off");
                if(File.Exists(overlaySettingFile))File.Replace(tmp,overlaySettingFile,null);
                else File.Move(tmp,overlaySettingFile);
                saved=true;
            }catch(IOException){}catch(UnauthorizedAccessException){}
            finally{if(tmp!=null)try{File.Delete(tmp);}catch(Exception){}}
            Txt("OverlaySaveError").Visibility=saved?Visibility.Collapsed:Visibility.Visible;
        }
        Render(true);
    }
    void PreviewOverlay(){
        bool brawl=DraftActive;
        Modal("OverlayPane",brawl?"길거리 난투 · 게임 위 안내 미리보기":"게임 위 안내 미리보기");
        Get<StackPanel>("RegularPreview").Visibility=brawl?Visibility.Collapsed:Visibility.Visible;
        Get<StackPanel>("BrawlPreview").Visibility=brawl?Visibility.Visible:Visibility.Collapsed;
        if(brawl){
            Get<Border>("ModalCard").Width=1072;
            int hero=DraftHeroId==0?13:DraftHeroId;
            var sample=new DraftRead{Ids=new uint[]{2739107182,3696726732,2163598980},
                Enhanced=new[]{false,true,false},Arc=true,Brawl=true,Specific=true,
                Bonuses=new[]{new[]{new DraftBonus{Id=1548066885}},DraftBonus.None,
                    new[]{new DraftBonus{Id=3633614685},new DraftBonus{Id=4139877411}}}};
            Get<Border>("BrawlWaitingPreview").Child=BrawlStrip(hero,null,false);
            Get<Border>("BrawlPickPreview").Child=BrawlStrip(hero,sample,true);
            Get<Border>("BrawlChoicesPreview").Child=DraftLayer(sample,hero);
        }else if(previewCard==null)Get<Border>("CoachPreview").Child=previewCard=CreateCard();
        Txt("OverlayStatus").Text=showOnGame?"게임 위에 표시 켜짐":"게임 위에 표시 꺼짐";
        Txt("OverlayStatus").Foreground=showOnGame?green:grey;
        Render(true);
    }
    void HideOverlay(){
        ForgetShot();previousTab=false;
        if(overlay!=null&&overlay.IsVisible)overlay.Hide();
    }
    static Viewbox CreateCard(){
        using(Stream xml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Overlay.xaml"))
            return (Viewbox)XamlReader.Load(xml);
    }
    void CreateOverlay(){
        liveCard=CreateCard();
        overlayPins=new Canvas{Width=424,Height=424,ClipToBounds=true};
        overlaySlots=new Canvas{Width=424,Height=424,IsHitTestVisible=false};
        BuildSlots(overlaySlots,false);
        var layers=new Grid{Width=424,Height=424,ClipToBounds=true};
        overlayLoot=new Canvas{Width=424,Height=424,IsHitTestVisible=false};
        overlayIntel=new Canvas{Width=424,Height=424,IsHitTestVisible=false};
        layers.Children.Add(overlayIntel);layers.Children.Add(overlayLoot);
        layers.Children.Add(overlaySlots);layers.Children.Add(overlayPins);
        campLayer=new Canvas{Width=424,Height=424,ClipToBounds=true,IsHitTestVisible=false};
        layers.Children.Add(campLayer);
        overlayMap=new Viewbox{Child=layers,Stretch=Stretch.Fill};
        overlayStage=new Canvas();
        overlayStage.Children.Add(overlayMap);overlayStage.Children.Add(liveCard);
        buildStripText=Text("",18,green,true);
        buildStrip=new Border{Background=B("F0112524"),CornerRadius=new CornerRadius(9),
            BorderBrush=B("7393CCB7"),BorderThickness=new Thickness(1),Padding=new Thickness(10,4,10,4),
            Visibility=Visibility.Collapsed,Child=new Viewbox{Stretch=Stretch.Uniform,Child=buildStripText}};
        overlayStage.Children.Add(buildStrip);
        overlay=new Window{
            Title="데드락 코치 · 게임 위 안내",WindowStartupLocation=WindowStartupLocation.Manual,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            Background=Brushes.Transparent,AllowsTransparency=true,
            ShowInTaskbar=false,ShowActivated=false,Topmost=true,Focusable=false,IsHitTestVisible=false,
            FontFamily=win.FontFamily,Foreground=white,Content=new Viewbox{Stretch=Stretch.Fill,Child=overlayStage}
        };
    }
    bool PrepareOverlay(){
        var handle=new WindowInteropHelper(overlay).EnsureHandle();
        // A layered, non-activating tool window passes mouse input to the game.
        // Only this app's own window receives style changes.
        int flags=WindowFlags(handle,ExStyle);
        SetWindowFlags(handle,ExStyle,flags|TransparentToolWindow);
        return (WindowFlags(handle,ExStyle)&TransparentToolWindow)==TransparentToolWindow;
    }
    void PositionOverlay(OverlayLayout layout,double scale,bool notice=false,bool regular=true){
        var bounds=layout.Bounds;
        liveCard.Visibility=overlayMap.Visibility=regular?Visibility.Visible:Visibility.Collapsed;
        buildStrip.Visibility=notice?Visibility.Visible:Visibility.Collapsed;
        if(notice){
            int height=(int)Math.Round(layout.Card.Width*40.0/392);
            var box=new D.Rectangle(layout.Card.Left,regular?layout.Card.Top-height-4:layout.Card.Bottom-height,layout.Card.Width,height);
            bounds=D.Rectangle.Union(bounds,box);
            PositionPart(buildStrip,box,bounds);
            buildStripText.Text=NoticeText();
        }
        var stage=overlayStage;
        stage.Width=bounds.Width;stage.Height=bounds.Height;
        PositionPart(liveCard,layout.Card,bounds);
        PositionPart(overlayMap,layout.Map,bounds);
        overlay.Width=bounds.Width/scale;overlay.Height=bounds.Height/scale;
        overlay.Left=bounds.X/scale;overlay.Top=bounds.Y/scale;
    }
    static void PositionPart(FrameworkElement part,D.Rectangle rect,D.Rectangle bounds){
        part.Width=rect.Width;part.Height=rect.Height;
        Canvas.SetLeft(part,rect.Left-bounds.Left);Canvas.SetTop(part,rect.Top-bounds.Top);
    }
    static readonly Point[] emptyPins=new Point[0];
    void OverlayPin(Canvas canvas,Point p,Brush color,bool warning){
        double size=warning?21:19;
        Ring(canvas,p.X,p.Y,size,ink,5.4);
        Ring(canvas,p.X,p.Y,size,color,2.8);
        if(!warning){
            var arrow=new Shape{Data=Geometry.Parse("M0 0 L16 0 8 10 Z"),Fill=color,Stroke=ink,StrokeThickness=1.4};
            Canvas.SetLeft(arrow,p.X-8);Canvas.SetTop(arrow,p.Y-34);canvas.Children.Add(arrow);
        }
    }
    void PaintOverlay(int seconds,bool aligned){
        PaintIntel(overlayIntel,seconds,aligned);
        PaintLoot(overlayLoot,seconds,aligned);
        PaintSlots(overlaySlots,seconds,aligned);
        bool risk=aligned&&showingRisk;
        bool confirmed=!tracking||movement.Lane>=0&&Now-movement.LastPlayer<4;
        bool show=aligned&&!QuietMap&&!risk&&returning<0&&!hidePins&&(confirmed||manualPin.HasValue||seconds>=570);
        var targets=show?mapTargets:emptyPins;
        Point threat=new Point(-1,-1);
        if(risk&&movement.OriginSpot.X>0&&movement.AlertUntil-Now>4.1)
            threat=new Point(movement.OriginSpot.X*424,movement.OriginSpot.Y*424);
        if(drawnTargets!=targets||drewRisk!=risk||drewPin!=manualPin.HasValue||lastThreat!=threat){
            var pins=overlayPins;
            pins.Children.Clear();
            foreach(var target in targets)OverlayPin(pins,target,manualPin.HasValue?green:mark,false);
            if(threat.X>=0)OverlayPin(pins,threat,danger,true);
            drawnTargets=targets;drewRisk=risk;drewPin=manualPin.HasValue;lastThreat=threat;
        }
        PaintCard(liveCard,seconds,risk,show,aligned);
        bool compact=mapSettings[8]==1;
        overlaySlots.Opacity=overlayIntel.Opacity=compact?0:1;
        overlayLoot.Opacity=compact&&!LowHealth&&Now>=peekUntil?0:1;
        PaintCamps(seconds,aligned);
    }
    void PaintCard(Viewbox card,int seconds,bool risk,bool show,bool aligned=true){
        bool stopped=clock.Manual?!clock.Running:clock.Paused;
        var time=(TextBlock)card.FindName("Time");
        time.Text=Stamp(seconds);
        time.Foreground=risk?white:stopped?grey:green;
        ((Border)card.FindName("Badge")).Background=risk?dangerBadge:stopped?mutedBadge:clockBadge;
        var action=(TextBlock)card.FindName("Action");
        bool pinned=show&&manualPin.HasValue;
        bool defend=show&&MapLive&&RoamWindow(seconds)&&movement.VisibleHere>=2&&
            (!tracking||movement.Lane>=0&&Now-movement.LastPlayer<4);
        string now=Txt("MainTip").Text;
        if(MapSuspended&&seconds>=120)now="지도 안내 중지 · 시간표 확인";
        if(show&&seconds>=120&&!(seconds>=270&&seconds<300))now=previousStage;
        if(ShopWindow(seconds))now="목표 금액 도달 · 안전하면 상점 확인";
        if(defend)now="적 여럿 · 파트너와 라인 수비";
        if(pinned)now="직접 표시한 위치 확인";
        if(stopped)now="일시 정지  ·  "+now;
        if(risk)now=Txt("WarningTitle").Text.Trim()+" · 후퇴";
        action.Text=now;action.Foreground=risk?danger:white;
        var next=Playbook.Goals.Find(goal=>goal.Time>seconds);
        int remaining=next.Time-seconds;
        var left=(TextBlock)card.FindName("Left");
        left.Text=remaining<60?remaining+"초 후":Stamp(remaining)+" 후";
        left.Foreground=remaining<=30?mark:grey;
        bool announce=ClockReady&&rift.Inline(seconds,next.Time);
        if(announce){left.Text=rift.Prefix(seconds);left.Foreground=gold;}
        var goalLabel=(TextBlock)card.FindName("Goal");
        goalLabel.Text=announce?rift.Caption(seconds):next.Label;
        if(ClockReady&&rift.Near(seconds)&&!risk&&!pinned&&!stopped)action.Text="균열이 표시된 다리와 아군 확인";
        if(aligned&&!risk&&returning>=0){
            action.Text=ReturnGuide(returning,seconds);action.Foreground=mark;
        }else if(!risk&&!LowHealth&&!QuietMap&&!MapSuspended&&SlotsEnabled&&slotNotice!=""&&!defend&&!rift.Near(seconds)){
            action.Text=slotNotice;action.Foreground=slotColor;
        }else if(!risk&&!LowHealth&&!QuietMap&&!MapSuspended&&SlotsEnabled&&!announce&&remaining>30&&nextSlot>=0&&slotDue[nextSlot]-seconds<remaining){
            left.Text=Stamp(slotDue[nextSlot]-seconds)+" 후";left.Foreground=slotColor;
            ((TextBlock)card.FindName("Goal")).Text=(EstimatedSlot(nextSlot)?"슬롯 추정 · ":"슬롯 · ")+slotSites[nextSlot].Name;
        }
        if(!risk&&!(aligned&&returning>=0)&&(!pinned||LowHealth)&&(!defend||LowHealth)&&!stopped){
            var advice=PersonalAction(seconds,aligned);
            if(advice!=""){action.Text=advice;action.Foreground=LowHealth||Shortfall>0?danger:green;}
        }
        if(!announce&&!risk&&!defend&&!pinned&&remaining>30)PaintBrokerGoal(seconds,left,goalLabel);
        int until;
        string objective=objectives.Nearest(seconds,out until);
        if(ClockReady&&!announce&&!risk&&returning<0&&objective!=""&&until<=30&&until<=remaining){
            left.Text=until<=0?"지금":Stamp(until)+" 후";left.Foreground=gold;
            ((TextBlock)card.FindName("Goal")).Text=objective;
        }
        if(!risk&&!stopped&&returning<0&&!LowHealth&&!Respawning&&aligned&&BridgeCountdown!=""&&!announce&&!InCombat&&now!=""&&remaining>20){
            left.Text=(300-seconds%300)+"초 후";left.Foreground=mark;
            ((TextBlock)card.FindName("Goal")).Text="다리 버프";
        }
        if(Respawning&&deathPlan&&!stopped){
            action.Text=DeathAdvice(seconds);action.Foreground=gold;
        }
        var cash=(TextBlock)card.FindName("Cash");
        ((Border)card.FindName("CashBox")).Visibility=HasCash||teamNote!=""?Visibility.Visible:Visibility.Collapsed;
        cash.Text=HasCash?(manualCash?"수동 ":GoalName!=""?GoalName+" ":"영혼 ")+balance.ToString("N0")+(Waiting?"":" / "+goalCost.ToString("N0")):"";
        if(!HasCash)cash.Text=teamNote;
        else if(PlanHint!=""&&Shortfall==0&&seconds%8>=5)cash.Text=PlanHint;
        else if(teamNote!=""&&Shortfall==0&&seconds%12>=9)cash.Text=teamNote;
        cash.Foreground=HasCash&&Shortfall>0?gold:!Waiting&&goalCost>0&&balance>=goalCost?green:grey;
        string extra=Shortfall>0?Forecast(seconds):CooldownHint(seconds);
        if(!risk&&returning<0&&!stopped&&!Respawning&&extra!=""){
            ((Border)card.FindName("CashBox")).Visibility=Visibility.Visible;
            cash.Text=extra;cash.Foreground=Shortfall>0?gold:grey;
        }
    }
    bool OverlayEnabled {
        get{return showOnGame&&!mini&&!closing&&!Blocking&&(clock.Manual||clock.Synced&&!clock.Lost(Now));}
    }
    void UpdateOverlay(bool active,D.Rectangle client){
        bool regular=OverlayEnabled,notice=ShowBuildNotice;
        if(!active||DraftActive||(!regular&&!notice)){HideOverlay();return;}
        if(overlay==null)CreateOverlay();
        if(!overlay.IsVisible&&!PrepareOverlay()){HideOverlay();return;}
        var src=HwndSource.FromHwnd(new WindowInteropHelper(overlay).Handle);
        if(src==null||src.CompositionTarget==null){HideOverlay();return;}
        double scale=src.CompositionTarget.TransformToDevice.M11;
        if(regular&&expandedMap&&ShowTab(client,scale)){
            if(!overlay.IsVisible)overlay.Show();
            return;
        }
        if(!expandedMap){
            if(previousTab){ForgetShot();previousTab=false;}
            if(regular)Snapshot(client);else ForgetShot();
        }else ForgetShot();
        PositionOverlay(RegularLayout(client),scale,notice,regular);
        liveCard.Opacity=mapSettings[4]/100.0;
        if(regular)PaintOverlay(last,MapAligned&&lastClient==client);
        if(!overlay.IsVisible)overlay.Show();
    }
 }
}
