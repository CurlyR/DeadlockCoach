using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Linq;
namespace LaneCoach{
 partial class Coach{
   void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
   void Shot(string s){
     var root=(FrameworkElement)win.Content;
     RenderShot(root,win.Width,win.Height,s);
   }
   void RenderShot(FrameworkElement root,double width,double height,string s){
     root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
     var bm=new RenderTargetBitmap((int)width,(int)height,96,96,PixelFormats.Pbgra32);
     bm.Render(root);
     var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bm));using(var f=File.Create(s+".png"))enc.Save(f);
   }
   void OverlayShot(string s,ImageSource underlay){
     var stage=overlayStage;
     var layer=overlayMap;
     var mapImage=new Image{Source=underlay,Stretch=Stretch.Fill,Width=layer.Width,Height=layer.Height};
     Canvas.SetLeft(mapImage,Canvas.GetLeft(layer));Canvas.SetTop(mapImage,Canvas.GetTop(layer));
     stage.Children.Insert(0,mapImage);
     RenderShot((FrameworkElement)overlay.Content,stage.Width,stage.Height,s);
     stage.Children.Remove(mapImage);
   }
   void CheckOverlay(){
     CreateOverlay();
     ChooseMode(true);
     Assert(!OverlayEnabled,"no recommendations before lock");
     var client=new System.Drawing.Rectangle(0,0,1920,1080);
     var pos=new OverlayLayout(client,initialMap);
     Assert(pos.Map==new System.Drawing.Rectangle(1488,642,421,421),"minimap crop at 1080");
     foreach(int h in new[]{720,900,1080,1440,2160}){
        var area=new System.Drawing.Rectangle(-2560,-220,h*16/9,h);
        foreach(var region in new[]{initialMap,new Region(.16,.18,.24,.24),new Region(0,0,.488,.488)}){
           var p=new OverlayLayout(area,region);
           Assert(area.Contains(p.Bounds)&&p.Card.Bottom<p.Map.Top,"card inside game and above map");
           Assert(p.Map.Left==area.Right-(int)Math.Round(.49*h)+region.Box(h).Left,"custom x");
           Assert(p.Map.Top==area.Bottom-(int)Math.Round(.49*h)+region.Box(h).Top,"custom y");
           PositionOverlay(p,1.5);
           Assert(Math.Abs(overlay.Left*1.5-p.Bounds.Left)<.01,"negative desktop + DPI");
        }
     }
     PositionOverlay(pos,1);
     clock.Set(289,true,Now);Consider(685,Now);Consider(685,Now);Render(true);
     Assert(OverlayEnabled,"manual timer works in overlay");
     PaintOverlay(289,true);
     var layer=overlayPins;
     Assert(layer.Children.Count==0,"no invented lane");
     Assert(((TextBlock)liveCard.FindName("Time")).Text=="04:49"&&((TextBlock)liveCard.FindName("Left")).Text=="11초 후","timer + next");
     Assert(((TextBlock)liveCard.FindName("Cash")).Text.Contains("685"),"wallet in card");
     tracking=false;lane=1;Render(true);PaintOverlay(289,true);
     Assert(layer.Children.Count==6,"both bridge markers");
     OverlayShot("single",diagram);Shot("one-monitor");
     PaintOverlay(289,false);Assert(layer.Children.Count==0,"stale map hidden");
     manualPin=new Point(190,218);currentDest="";Render(true);PaintOverlay(289,true);
     Assert(layer.Children.Count==3&&Canvas.GetLeft(layer.Children[0])==171,"custom pin");
     hidePins=true;manualPin=null;Render(true);PaintOverlay(289,true);
     Assert(layer.Children.Count==0,"pins hidden");
     hidePins=false;latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);
     goodTime=Now;mapH=1080;movement.OriginSpot=new System.Drawing.PointF(.4f,.48f);
     movement.AlertUntil=Now+6;movement.Message="왼쪽에서 적 접근 추정 · 뒤로 빠지고 핑";
     Render(true);PaintOverlay(289,true);
     Assert(layer.Children.Count==2&&((TextBlock)liveCard.FindName("Action")).Text.Contains("후퇴"),"warning replaces targets");
     OverlayShot("single-risk",diagram);
     movement.AlertUntil=-100;Render(true);PaintOverlay(289,true);
     Assert(layer.Children.Count==6,"warning cleared");
     clock.Set(300,true,Now);Render(true);PaintOverlay(300,true);
     Assert(((TextBlock)liveCard.FindName("Left")).Text=="01:00 후","new goal");
     clock.Set(48,true,Now);manualCash=true;balance=844;Render(true);PaintOverlay(48,true);
     Assert(((TextBlock)liveCard.FindName("Action")).Text.Contains("상점")&&mapTargets[0]==Shops[1],"shop marker matches guidance");
     balance=44;Render(true);PaintOverlay(48,true);
     Assert(!((TextBlock)liveCard.FindName("Action")).Text.Contains("상점")&&mapTargets[0]==Crossings[1],"purchase cleared");
     manualCash=false;
     mini=true;Assert(!OverlayEnabled,"no mini overlap");mini=false;
     ChooseMode(false);Assert(!OverlayEnabled,"dual disables overlay");
     clock.Reset();clock.Observe(50,Now-8,true);clock.Observe(51,Now-7,true);
     ChooseMode(true);Assert(clock.Synced&&!OverlayEnabled,"lost auto clock hides overlay");
     Reset();tracking=true;ChooseMode(System.Windows.Forms.Screen.AllScreens.Length==1);
     Console.WriteLine("Single / dual layout, targets, timer, wallet and warnings passed");
   }
   void Test(){
     try{
        Version next;
        var bytes=System.Text.Encoding.ASCII.GetBytes("abc");
        var goodAsset=new Updater.Asset{name="DeadlockCoach.exe",browser_download_url="https://github.com/CurlyR/DeadlockCoach/releases/download/v3.4.5/DeadlockCoach.exe",state="uploaded",size=3,digest="sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"};
        var release=new Updater.Release{tag_name="v3.4.5",assets=new[]{goodAsset}};
        Assert(Updater.Select(release,new Version(2,0,0,0),out next)==goodAsset,"new release");
        Assert(Updater.Valid(bytes,goodAsset),"correct checksum");
        bytes[2]++;Assert(!Updater.Valid(bytes,goodAsset),"reject altered file");
        Assert(Updater.Select(release,new Version(3,4,5,0),out next)==null,"same release");
        Assert(Updater.Select(release,new Version(3,4,6,0),out next)==null,"no downgrade");
        release.prerelease=true;
        Assert(Updater.Select(release,new Version(1,0),out next)==null,"no prerelease");
        release.prerelease=false;goodAsset.browser_download_url="https://example.org/DeadlockCoach.exe";
        Assert(Updater.Select(release,new Version(1,0),out next)==null,"reject other host");
        Init(false);
        var test=new MatchClock();
        test.Observe(19,0,true);test.Observe(20,1,true);Assert(test.Synced&&test.Time(1)==20,"lock");
        test.Observe(502,1.9,true);Assert(test.Time(2)==21,"skip");test.Observe(22,3,true);
        test.Observe(22,4,true);test.Observe(22,5,true);Assert(test.Paused&&test.Time(6)==22,"pause");
        test.Observe(23,6,true);Assert(!test.Paused &&test.Time(6)==23,"resume");
        Assert(test.Lost(13)&&test.Time(100)==28,"stale");
        test.Observe(1,100,true);test.Observe(2,101,true);Assert(test.Time(101)==2,"reset");
        test.Set(500,true,102);test.Toggle(105);Assert(test.Time(107)==503,"hold");test.Toggle(107);Assert(test.Time(110)==506,"play");
        Assert(ReadTime("05:12")==312&&ReadTime("530")==330&&ReadTime("2:78")==-1,"input");
        Shot("home");
        CheckOverlay();
        Assert(Txt("CashMode").Text=="자동 인식 대기","default auto wallet");
        var first=new WalletSample{Amount=619,Height=1080};
        AcceptWallet(first,walletVersion,Now-4);
        AcceptWallet(first,walletVersion,Now);
        Assert(!HasCash,"stale pair blocked");
        AcceptWallet(first,walletVersion,Now);
        Assert(!clock.Synced && Txt("Money").Text=="619" && Txt("Buy").Text.Contains("181"),"wallet without time");
        Assert(Txt("SmStatus").Text.Contains("619"),"mini below target");
        Shot("wallet");
        int prior=walletVersion;
        Get<TextBox>("CashEntry").Text="1500";SetCash();
        AcceptWallet(first,prior,Now);Assert(manualCash&&balance==1500,"manual wins");
        Shot("fixed");AutoCash();Assert(!manualCash&&!HasCash,"automatic restored");
        AcceptWallet(first,walletVersion,Now);
        AcceptWallet(null,walletVersion,Now);
        AcceptWallet(first,walletVersion,Now);
        Assert(!HasCash,"focus loss resets observations");
        Reset();
        if(Directory.Exists("soultest")){
            int[] values={1046,2652,3645,3054,3055,2883,7407,3629,2765,4987,3888,265,2766,-1,-1,-1,1657,-1,-1,7173,-1,-1,-1,-1,-1,-1,-1,-1,-1,0,4493,-1,-1,-1,-1};
            var files=Directory.GetFiles("soultest","*-*.png");Array.Sort(files);
            int i=0;
            foreach(var f in files){
                int h=int.Parse(Path.GetFileNameWithoutExtension(f).Split('-')[1]);
                var box=new System.Drawing.Rectangle(0,(int)Math.Round(.75*h)-(int)Math.Round(.65*h),(int)Math.Round(.27*h),(int)Math.Round(.17*h));
                using(var img=new System.Drawing.Bitmap(f))
                using(var strip=img.Clone(box,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
                   var sampleCash=System.Threading.Tasks.Task.Run(()=>GameClock.RecognizeWallet(strip,h,wallet,false,false)).Result;
                   Assert(sampleCash.Amount==values[i++],"auto find "+f+" read="+sampleCash.Amount);
                   AcceptWallet(sampleCash,walletVersion,Now);AcceptWallet(sampleCash,walletVersion,Now);
                   if(sampleCash.Amount>=0)Assert(HasCash && balance==sampleCash.Amount,"readback");
                   Reset();
                }
            }
            Console.WriteLine("Standalone wallet OCR passed "+i+" samples.");
        }
        var spawnClock=new MatchClock();
        spawnClock.Observe(79,0,true);spawnClock.Observe(78,1,true);spawnClock.Observe(77,2,true);
        Assert(!spawnClock.Synced,"no countdown lock");
        Consider(600,Now); Consider(601,Now);Assert(balance==601,"cash initial");
        Consider(6010,Now); Assert(Now-goodBalance>2.4,"no false threshold");
        Consider(601,Now);Consider(681,Now);Assert(balance==681,"cash recovers");
        Consider(820,Now);Consider(881,Now);Assert(balance==881,"threshold");
        clock.Set(48,false,Now);Render(true);Assert(Txt("MainTip").Text.Contains("아이템"),"shop");
        Consider(61,Now);Consider(61,Now);Render(true);Assert(!Txt("MainTip").Text.Contains("아이템"),"spent");
        Reset();
        if(Directory.Exists("ocrtest")&&Directory.Exists("soultest")){
            var reader=new ClockReader();var cash=new SoulReader();
            foreach(string file in Directory.GetFiles("ocrtest","*-*.png")){
              string code=Path.GetFileNameWithoutExtension(file);
              var path=Path.Combine("soultest",code+".png");
              if(!File.Exists(path))continue;
              int h=int.Parse(code.Split('-')[1]);
              using(var b=new System.Drawing.Bitmap(file))using(var m=new System.Drawing.Bitmap(path)){
                  int time=ReadTime(code.Substring(0,4));
                  var r=GameClock.Roi(b.Width,h);
                  var w=wallet.Box(h);w.Y+=(int)Math.Round(.75*h)-(int)Math.Round(.65*h);
                  using(var c=b.Clone(r,System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                  using(var cc=m.Clone(w,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
                     int a=reader.Read(c),z=cash.Read(cc);
                     Console.WriteLine(code+" elapsed="+a+"/"+time+" balance="+z);
                     Assert(a==time,"bad time "+code);
                     Assert(z>=0,"unreadable "+code);
                  }
              }
            }
        }
        
        var mov=new Movement();
        for(int i=0;i<=7;i++)mov.Step(new System.Drawing.PointF(.51f,.48f),new[]{new System.Drawing.PointF(.14f+i*.044f,.5f)},.3*i,-1);
        Assert(mov.Lane==1 && mov.AlertUntil>3,"cross lane warning");
        Console.WriteLine(mov.Message);
        var still=new Movement();
        for(int i=0;i<12;i++)still.Step(new System.Drawing.PointF(.2f,.48f),new[]{new System.Drawing.PointF(.19f,.52f)},.3*i,-1);
        Assert(still.Lane==0 && still.AlertUntil<0,"regular laner");
        if(File.Exists("latest38731.png")){
            using(var frame=new System.Drawing.Bitmap("latest38731.png")){
               var zone=new System.Drawing.Rectangle(72,92,562,562);
               using(var crop=frame.Clone(zone,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
                   var me=Player.Locate(crop);var others=Visitors.Find(crop);
                   Console.WriteLine("Marker "+me+" enemies "+others.Length+" yellow "+Movement.YellowSide(crop));
                   clock.Set(289,false,Now);
                   for(int j=0;j<5;j++)See(new ViewFrame{Me=me,Others=others,Flip=Movement.YellowSide(crop)},Now);
                   mapH=1440;latestMap=ViewFrame.From(frame);map=new Region(.05,.064,.39,.39);goodTime=Now;
                   Consider(805,Now);Consider(810,Now);Render(true);Shot("onmap");
                   PositionOverlay(new OverlayLayout(new System.Drawing.Rectangle(0,0,2560,1440),map),1);
                   PaintOverlay(289,MapLive);
                   OverlayShot("sample-overlay",ViewFrame.Crop(latestMap,map,mapH));
                   movement=mov;movement.LastPlayer=Now;movement.AlertUntil=Now+6;goodTime=Now;Render(true);Shot("danger");Reset();
               }
            }
        }
        Modal("HudPane","화면 인식 영역");Calibrate(0,0,0);Shot("hud");ClosePanel();
        foreach(int t in new[]{90,120,150,230,270,300,480,600,660,720,1080,1200,1500,2100,3000,3600,5999,59999}){
            clock.Set(t,false,Now);Render();
            if(new[]{270,600,2100}.Contains(t))Shot("time"+t);
        }
        Choose();Shot("input");Get<TextBox>("Entry").Text="450";Commit(false);Assert(clock.Time(Now)==290,"set");
        Modal("InfoPane","데드락 코치 사용법");Shot("help");
        Modal("TablePane","일반전 시간표");MakeSchedule();Shot("table");ClosePanel();
        Get<Viewbox>("Dashboard").Visibility=Visibility.Collapsed;Get<Grid>("Small").Visibility=Visibility.Visible;
        win.Width=406;win.Height=118;Shot("mini");
        if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true") {
        var sample=new Coach();sample.Init(true);
        var handle=new System.Windows.Interop.WindowInteropHelper(sample.win).EnsureHandle();
        sample.CreateOverlay();Assert(sample.PrepareOverlay(),"click through");
        sample.PositionOverlay(new OverlayLayout(new System.Drawing.Rectangle(-30000,-30000,1920,1080),initialMap),1);
        sample.overlay.Show();
        int flags=WindowFlags(new System.Windows.Interop.WindowInteropHelper(sample.overlay).Handle,ExStyle);
        Assert((flags&TransparentToolWindow)==TransparentToolWindow&&(flags&0x80000)!=0,"nonactivating layered tool window");
        sample.HideOverlay();Assert(!sample.overlay.IsVisible,"hidden");
        sample.ChangeMode(true);Assert(sample.single,"single enabled");
        sample.ChangeMode(false);Assert(!sample.single,"dual restored");
        Console.WriteLine("Native overlay flags 0x{0:X} Ctrl+F10 {1}",flags,sample.hotMode);
        Console.WriteLine("Bounds {0} {1} {2} {3} shortCuts {4} {5}",sample.win.Left,sample.win.Top,sample.win.Width,sample.win.Height,sample.hotMini,sample.hotPlay);
        sample.win.Close();
        }
        overlay.Close();
        Console.WriteLine("All tests passed");
     } catch(Exception e){Console.WriteLine(e); Environment.ExitCode=1;}
   }
 }
}

