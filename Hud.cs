using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;

namespace LaneCoach {
 struct Region {
    public double X,Y,W,H;
    public Region(double x,double y,double w,double h){X=x;Y=y;W=w;H=h;}
    public D.Rectangle Box(int h) {return new D.Rectangle((int)Math.Round(X*h),(int)Math.Round(Y*h),(int)Math.Round(W*h),(int)Math.Round(H*h));}
 }
 sealed class ViewFrame {
    public int Height,Flip=-1,WaveMask,BridgeMask,Alignment;
    public D.Rectangle Client;
    public MapEvidence Intel;
    public sbyte[] Camps;
    public bool CampsFlipped;
    public bool AlternateChecked;
    public int AlternateAlignment;
    public D.Rectangle Adjustment;
    public D.PointF Me=new D.PointF(-1,-1);
    public D.PointF[] Others=new D.PointF[0];
    public BitmapSource Map,ClockArea,ShopArea;
    public static BitmapSource From(D.Bitmap b){
        var bits=b.LockBits(new D.Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,D.Imaging.PixelFormat.Format32bppRgb);
        try {
            var img=BitmapSource.Create(b.Width,b.Height,96,96,PixelFormats.Bgr32,null,bits.Scan0,bits.Stride*b.Height,bits.Stride);
            img.Freeze();return img;
        } finally{b.UnlockBits(bits);}
    }
    public static BitmapSource Crop(BitmapSource src,Region zone,int h) {
        if(src==null)return null;
        var b=zone.Box(h);
        var sub=new CroppedBitmap(src,new Int32Rect(b.X,b.Y,Math.Min(b.Width,src.PixelWidth-b.X),Math.Min(b.Height,src.PixelHeight-b.Y)));
        sub.Freeze();return sub;
    }
 }
 static partial class GameClock {
    static D.Bitmap ReadPart(IntPtr win,int x,int y,int w,int h){
        if(GetForegroundWindow()!=win)throw new InvalidOperationException();
        var bmp=new D.Bitmap(w,h,D.Imaging.PixelFormat.Format32bppRgb);
        try{using(var g=D.Graphics.FromImage(bmp))g.CopyFromScreen(x,y,0,0,bmp.Size);return bmp;}
        catch{bmp.Dispose();throw;}
    }
    internal static bool AlignedCrop(ViewFrame frame,D.Bitmap crop,D.Rectangle box,int side){
        D.Rectangle delta;
        frame.Alignment=MapGuard.Inspect(crop,out delta);
        if(delta.IsEmpty)return frame.Alignment>=0;
        delta.Offset(box.Location);
        if(delta.Width<180||!new D.Rectangle(0,0,side,side).Contains(delta))frame.Alignment=-1;
        else frame.Adjustment=delta;
        return false;
    }
    public static ViewFrame Frame(Region map,bool readWaves,bool preview,Region? other,bool? campSide,bool track) {
        IntPtr old=IntPtr.Zero;
        try{
            IntPtr win=ForegroundGame();
            if(win==IntPtr.Zero)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point origin=new Point();
            if(!GetClientRect(win,out rc)||!ClientToScreen(win,ref origin)||rc.R<600||rc.B<400)return null;
            int h=rc.B;
            var frame=new ViewFrame{Height=h,Client=new D.Rectangle(origin.X,origin.Y,rc.R,rc.B)};
            int side=(int)Math.Round(h*.49);
            using(var source=ReadPart(win,origin.X+rc.R-side,origin.Y+h-side,side,side)){
                if(preview)frame.Map=ViewFrame.From(source);
                if(preview&&rc.R>=rc.B){
                    frame.ClockArea=HudPreview(win,origin,rc.R,h,false);
                    frame.ShopArea=HudPreview(win,origin,rc.R,h,true);
                }
                if(other.HasValue){
                    using(var alternate=source.Clone(other.Value.Box(h),D.Imaging.PixelFormat.Format32bppRgb))
                        frame.AlternateAlignment=MapGuard.Inspect(alternate);
                    frame.AlternateChecked=true;
                }
                var box=map.Box(h);
                using(var crop=source.Clone(box,D.Imaging.PixelFormat.Format32bppRgb)){
                    // Keep layout detection alive before clock lock, without running
                    // readers whose results the dashboard would discard.
                    if(!AlignedCrop(frame,crop,box,side)||!track)return GetForegroundWindow()==win?frame:null;
                    frame.Me=Player.Locate(crop);
                    frame.Flip=Movement.YellowSide(crop);
                    frame.Others=Visitors.Find(crop);
                    frame.BridgeMask=BridgeReader.Find(crop);
                    frame.Intel=MapIntelReader.Read(crop);
                    if(campSide.HasValue){
                        frame.CampsFlipped=campSide.Value;
                        frame.Camps=Coach.ReadCampIcons(crop,frame.CampsFlipped);
                    }
                    if(readWaves)frame.WaveMask=Waves.Find(crop);
                }
            }
            return GetForegroundWindow()==win?frame:null;
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }
 partial class Coach{
    bool hudOn=true,frameBusy,manualCash,editMoney,flipped,hidePins;
    int lane=1,goalCost=800,balance=-1,suggested=-1,framesVersion;
    double nextFrame,goodTime=-100,goodBalance=-100;
    static Region initialMap=new Region(.090,.084,.390,.390),initialMoney=new Region(.100,.056,.103,.052);
    Region map=initialMap,wallet=initialMoney;
    BitmapSource latestMap,latestWallet;
    int mapH,cashH;
    string currentDest="";
    Point? manualPin;
#if TEST
    ImageSource diagram;
#endif
    // A match-local correction is separate from the user's saved HUD profile.
    // Readers and every overlay layer must use the same physical square.
    int registeredVersion=-1,proposedVersion=-1;
    Region registeredMap;
    D.Rectangle proposedMap;
    double proposedAt;
    bool laneLandmarks;
    Region Radar{get{return registeredVersion==framesVersion?registeredMap:map;}}
    bool Calibrating(ViewFrame frame,double at){
        var r=frame.Adjustment;
        if(r.IsEmpty){proposedVersion=-1;return false;}
        goodTime=-100;
        if(proposedVersion==framesVersion&&at>proposedAt&&at-proposedAt<=2&&
           Math.Abs(proposedMap.X-r.X)<=3&&Math.Abs(proposedMap.Y-r.Y)<=3&&Math.Abs(proposedMap.Width-r.Width)<=3){
            double h=frame.Height;
            ForgetMap();
            registeredMap=new Region(r.X/h,r.Y/h,r.Width/h,r.Height/h);
            registeredVersion=framesVersion;
            proposedVersion=-1;nextFrame=0;
        }else{
            proposedVersion=framesVersion;proposedMap=r;proposedAt=at;
        }
        return true;
    }
    void UpdateHud(double now){
        if(!hudOn||tabHeld)return;
        bool track=ClockReady;
        bool preview=latestMap==null||now>=nextPreview;if(preview)nextPreview=now+1.5;
        frameBusy=true;
        nextFrame=now+(track?.23:.90);
        var version=framesVersion;Region radar=Radar;bool readWaves=returnOn;Region? other=OtherLayout(now);
        bool? campSide=CampTimersEnabled&&ClockMoving&&clock.Time(now)>=120?(bool?)flipped:null;
        ThreadPool.QueueUserWorkItem(delegate{
            var data=GameClock.Frame(radar,readWaves,preview,other,campSide,track);
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                frameBusy=false;
                if(version!=framesVersion||data==null)return;
                if(data.ClockArea!=null){clockPreview=data.ClockArea;queuePreview=data.ShopArea;previewHeight=data.Height;}
                if(BetterLayout(data)){
                    LoadProfile(1-profileIndex);profilePinned=true;
                    ProfileNotice("지도 배치를 세 번 확인해 자동으로 선택했어요.");return;
                }
                if(Calibrating(data,now))return;
                GuardMap(data.Alignment);
                laneLandmarks=data.Alignment==1;
                bool active=(clock.Manual||clock.Synced&&!clock.Lost(Now));
                if(active || clock.Game){
                    if(data.Map!=null){mapH=data.Height;latestMap=data.Map;}
                    if(track&&active&&!MapSuspended&&data.Alignment>=0){goodTime=now;lastClient=data.Client;See(data,now);}
                }
                PaintHud(clock.Time(Now));
            }));
        });
    }
    void ResetHud(bool keepHero=false){
        if(!keepHero){ForgetHero();ResetTopBar();}
        ClearShop();ClearVitals();ClearLoot();ClearGuidance();
        framesVersion++;manualCash=false;InvalidateWallet();
        latestMap=latestWallet=clockPreview=queuePreview=null;nextPreview=0;
        badLayout=false;guardVotes=0;goodBalance=goodTime=-100;
        Get<Image>("Preview").Source=null;
        Get<Viewbox>("PinEditor").Visibility=Visibility.Collapsed;
        manualPin=null;currentDest="";movement=new Movement();directionVotes=0;
    }
    bool MapLive {get{return !MapSuspended&&hudOn&&latestMap!=null&&Now-goodTime<1.5;}}
    void PaintHud(int s){
        bool valid=HasCash;
        int n=valid?balance:-1;
        Txt("Money").Text=n<0?"—":n.ToString("N0");
        ShopLabels();
        ShowMoney(n);PaintPlan();
        if(s>=35&&s<90&&(Waiting||goalCost==0)){
            Txt("MainTip").Text="병사와 영혼을 챙기며 구매 준비";
            Txt("Detail").Text="상점에서 필요한 아이템을 빠른 구매에 등록해요.\n목표가 잡히면 보유 영혼과 비교해 알려드려요.";
        }else if(s>=35 && s<90){
            Txt("MainTip").Text=(n>=goalCost?"안전하면 첫 아이템을 사요":n>=0?"다음 병사와 영혼을 챙겨요":"첫 웨이브 뒤 잔액을 확인해요");
            Txt("Detail").Text=(n>=goalCost?"보유 영혼이 구매 목표에 도달했어요. 상점에 다녀온 뒤 먹을 수 있는 다음 병사를 확인해요.":n>=0?"상대가 장전할 때 짧게 압박해요. 우리 병사가 쓰러지면 상대의 공중 구슬을 쏴서 영혼을 뺏어요.":"보유 영혼이 목표에 도달했는지 직접 확인해요. 부족하면 다음 병사를 잡고 공중 구슬도 쏘세요.");
        }
        ShowRift(s);DrawTarget(s);Explain(s);UpdateSlotTimers(s);UpdateCampTimers(s);
        PaintIntel(Get<Canvas>("IntelSites"),s,MapAligned);
        PaintDashboardCamps(s);
        PaintSlots(Get<Canvas>("SlotSites"),s,!MapSuspended);
        PaintLoot(Get<Canvas>("LootSites"),s,MapAligned);
        DisplayVitals(s);DisplayTools(s);DisplayGuide(s);PaintBrokerTiming(s);PaintCounters();PaintLanePanel(s);
        if(previewCard!=null&&currentGoal>=0&&Blocking&&Get<StackPanel>("OverlayPane").Visibility==Visibility.Visible)
            PaintCard(previewCard,s,showingRisk,!hidePins);
    }
    void EditCost(int d){
        manualPrice=Math.Max(800,Math.Min(6400,(Waiting?0:goalCost)+d));
        ChooseShop(ShopMode.Manual);
    }
    void SetCash(){
        int n;
        if(!int.TryParse(Get<TextBox>("CashEntry").Text.Replace(",","").Trim(),out n)||n<0||n>99999){
            Txt("MoneyErr").Text="0에서 99,999 사이의 숫자를 입력하세요.";return;
        }
        manualCash=true;InvalidateWallet();balance=n;ClosePanel();PaintHud(clock.Time(Now));
    }
    void Calibrate(int dx,int dy,int zoom,bool clear=false) {
        if(clear||dx!=0||dy!=0||zoom!=0){profilePinned=true;ClearGuidance();}
        Get<Viewbox>("PinEditor").Visibility=Visibility.Collapsed;
        if(editExtra!=0){CalibrateExtra(dx,dy,zoom,clear);return;}
        var z=editMoney?wallet:map;
        double step=editMoney?.002:.006;
        if(clear)z=editMoney?initialMoney:initialMap;
        double nw=Math.Min(editMoney?.19:.488,Math.Max(editMoney?.055:.18,z.W+2*zoom*step));
        double nh=editMoney?nw*.505:nw;
        z.X=Math.Max(0,Math.Min((editMoney?.268:.488)-nw,z.X+step*dx+(z.W-nw)/2));
        z.Y=Math.Max(0,Math.Min((editMoney?.168:.488)-nh,z.Y+step*dy+(z.H-nh)/2));
        z.W=nw;z.H=nh;
        if(editMoney){
           if(clear||dx!=0||dy!=0||zoom!=0){
              calibrated=!clear;wallet=clear?initialMoney:z;InvalidateWallet();
           }
        }else if(!map.Equals(z)){
           map=z;guardVotes=0;badLayout=false;goodTime=-100;movement=new Movement();directionVotes=0;currentDest="";
        }
        framesVersion++;ClearVitals();ClearLoot();
        var prev=editMoney?ViewFrame.Crop(latestWallet,wallet,cashH):ViewFrame.Crop(latestMap,map,mapH);
        Get<Image>("Preview").Source=prev;
        if(!editMoney&&prev!=null)Get<Viewbox>("PinEditor").Visibility=Visibility.Visible;
        Txt("NoPreview").Visibility=prev==null?Visibility.Visible:Visibility.Collapsed;
        AreaLabels();
        Btn("EditMap").Foreground=editMoney?grey:green;
        Btn("EditCash").Foreground=editMoney?green:grey;
        Btn("VideoToggle").Content=hudOn?"HUD 인식 끄기":"HUD 인식 켜기";
        Txt("TuneText").Text=editMoney?"큰 영혼 숫자만 들어오게 맞추세요. 기본 위치를 누르면 영혼 아이콘을 자동으로 찾아요.":"원형 미니맵이 정사각형의 중앙에 오게 맞추세요. 위아래 기지가 모두 보여야 해요.";
        Txt("TuneAmount").Text=String.Format("가로 {0:F1}%    세로 {1:F1}%   (화면 높이 기준)",z.W*100,z.H*100);
    }
    void InitHud(){
        Bind("ReturnToggle",()=>{
            returnOn=!returnOn;movement.Return.Clear();
            Btn("ReturnToggle").Content=returnOn?"복귀 알림 끄기":"복귀 알림 켜기";
            PaintHud(clock.Time(Now));
        });
        Bind("Track",()=>{manualFlip=false;tracking=true;movement.Return.Clear();directionVotes=0;manualPin=null;currentDest="";if(movement.Lane>=0)lane=movement.Lane;PaintHud(clock.Time(Now));});
        for(int i=0;i<3;i++){
           int k=i;Bind("Lane"+i,()=>{tracking=false;lane=k;movement.Return.Clear();manualPin=null;currentDest="";PaintHud(clock.Time(Now));});
        }
        Bind("Pins",()=>{hidePins=!hidePins;manualPin=null;currentDest="";PaintHud(clock.Time(Now));});
        Bind("Flip",()=>{manualFlip=true;flipped=!flipped;manualPin=null;currentDest="";MakeMap();PaintHud(clock.Time(Now));});
        InitSlots();
        Bind("Cheaper",()=>EditCost(-800));Bind("Dearer",()=>EditCost(800));
        Bind("Tune",()=>{editExtra=0;editMoney=false;Modal("HudPane","화면 인식 영역");Calibrate(0,0,0);});
        Bind("EditMap",()=>{editExtra=0;editMoney=false;Calibrate(0,0,0);});Bind("EditCash",()=>{editExtra=0;editMoney=true;Calibrate(0,0,0);});
        Bind("VideoToggle",()=>{hudOn=!hudOn;ResetHud();ResetAutoMode();Calibrate(0,0,0);});
        Bind("ClearArea",()=>Calibrate(0,0,0,true));
        Bind("GoLeft",()=>Calibrate(-1,0,0));Bind("GoUp",()=>Calibrate(0,-1,0));
        Bind("GoDown",()=>Calibrate(0,1,0));Bind("GoRight",()=>Calibrate(1,0,0));
        Bind("Shrink",()=>Calibrate(0,0,-1));Bind("Grow",()=>Calibrate(0,0,1));
        Bind("Wallet",()=>{
            Modal("MoneyPane","보유 영혼 입력");
            Txt("MoneyErr").Text="상위 아이템을 살 때는 보유 부품 가격을 뺀 금액을 목표로 설정하세요.";
            var e=Get<TextBox>("CashEntry");e.Text=balance<0?"":balance.ToString();e.Focus();e.SelectAll();
        });
        Bind("CashSubmit",SetCash);
        Bind("CashAuto",AutoCash);Bind("RestoreCash",AutoCash);
        Bind("CashZone",()=>{editExtra=0;editMoney=true;Modal("HudPane","보유 영혼 인식 영역");Calibrate(0,0,0);});
        var grid=Get<Grid>("MapArea");
        grid.MouseLeftButtonDown+=(o,e)=>{
            var keys=System.Windows.Input.Keyboard.Modifiers;
            if(keys==(System.Windows.Input.ModifierKeys.Control|System.Windows.Input.ModifierKeys.Shift)){
                e.Handled=true;MarkDashboardCamp(e.GetPosition(grid));return;
            }
            if((keys&System.Windows.Input.ModifierKeys.Shift)!=0)return;
            hidePins=false;manualPin=e.GetPosition(grid);currentDest="";DrawTarget(clock.Time(Now));
        };
        grid.MouseRightButtonDown+=(o,e)=>{manualPin=null;currentDest="";DrawTarget(clock.Time(Now));};
        MakeMap();
    }
 }
}

