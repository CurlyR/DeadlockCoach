using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Linq;
namespace LaneCoach{
 partial class Coach{
   void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
   void CheckBuildGuide(){
     Txt("StructureLine").Visibility=Txt("LiveInfo").Visibility=Visibility.Visible;
     Shot("full-card");
     var header=Btn("Builds");
     Assert(header.TranslatePoint(new Point(0,header.ActualHeight),Get<Border>("LiveCard")).Y<=-4,"actions clear all five status lines");
     Render(true);
     Assert(builds.Count==44&&builds.Sum(h=>h.Choices.Length)==99,"hero/build snapshot count");
     Assert(builds.Select(h=>h.Korean).Distinct().Count()==builds.Count,"one row per hero");
     foreach(var h in builds){
        Assert(h.Choices.Length>=1&&h.Choices.Length<=3&&h.Choices.Select(c=>c.Id).Distinct().Count()==h.Choices.Length,"unique builds within hero");
        Assert(h.Matches(BuildHero.Normalize(h.English))&&h.Matches(BuildHero.Normalize(h.Korean)),"hero lookup");
     }
     var haze=builds.Single(h=>h.Matches("ㅎㅇㅈ"));
     Assert(haze.Korean=="헤이즈"&&haze.Matches(BuildHero.Normalize(" HaZe "))&&haze.Featured("1099888").Id=="1099888","initials, case and secondary build");
     Assert(builds.Single(h=>h.Matches("에이브람스")).Korean=="에이브럼스"&&builds.Single(h=>h.Matches("모크릴")).Matches(BuildHero.Normalize("Mo & Krill")),"hero aliases");
     OpenBuilds();
     var tiles=Get<WrapPanel>("BuildHeroes");
     var choices=Get<WrapPanel>("BuildOptions");
     var query=Get<TextBox>("BuildQuery");
     Assert(tiles.Children.Count==44&&choices.Children.Count==0,"wait for selection");
     ShowHeroes(haze);Shot("builds");
     Assert(choices.Children.Count==3&&Get<ScrollViewer>("RosterScroll").ViewportHeight<=440&&tiles.ActualHeight>0&&Get<StackPanel>("BuildPane").ActualHeight<840,"builds fit dashboard");
     var y=query.TranslatePoint(new Point(),Get<Grid>("Modal")).Y;
     query.Text="743470";Shot("build-search");
     Assert(Math.Abs(y-query.TranslatePoint(new Point(),Get<Grid>("Modal")).Y)<1,"fixed query position");
     Assert(tiles.Children.Count==1&&choices.Children.Count==2&&Txt("BuildName").Text.Contains("비밥")&&((Button)choices.Children[0]).ToolTip.ToString().Contains("743470"),"exact number first");
     string copied="";
     CopyBuild(haze,haze.Choices[2],v=>copied=v);
     Assert(copied=="211035"&&Txt("BuildBadge").Text.Contains(copied)&&!Blocking,"numeric copy closes panel");
     copiedUntil=0.000001;Render(true);Assert(Txt("BuildBadge").Text=="영웅 빌드 번호","reset badge");
     OpenBuilds();
     CopyBuild(haze,haze.Choices[1],v=>{throw new System.Runtime.InteropServices.COMException();});
     Assert(Blocking&&Txt("BuildResult").Text.Contains("1099888"),"manual fallback");
     query.Text="999999999";
     Assert(tiles.Children.Count==0&&choices.Children.Count==0,"no stale results");
     ClosePanel();OpenBuilds();
     Assert(query.Text==""&&tiles.Children.Count==44&&Txt("BuildName").Text.Contains("헤이즈"),"reopen with full catalog");
     ClosePanel();FirstMatch();Shot("first-match");
     Assert(Get<StackPanel>("FirstPane").ActualHeight<820,"first match guide fits");
     ClosePanel();
     Console.WriteLine("Hero builds, search, copy, first match guide and layout passed");
   }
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
   void CheckUnifiedView(){
     var folder=Path.Combine(Path.GetTempPath(),"CoachOverlay-"+Guid.NewGuid().ToString("N"));
     string path=Path.Combine(folder,"overlay.txt");
     bool initial=showOnGame;
     var toggle=Get<ToggleButton>("OverlaySwitch");
     try{
       Assert(ReadOverlaySetting(path,1)&&!ReadOverlaySetting(path,2),"first-run defaults");
       overlaySettingFile=path;
       SetOverlay(false);
       clock.Set(289,false,Now);Render(true);
       var board=Get<StackPanel>("LaneBoard");
       var title=Txt("LaneTitle").Text;
       var pos=new Point(win.Left,win.Top);
       var size=new Size(win.Width,win.Height);
       var pins=mapTargets.ToArray();
       var oldLane=lane;
       Shot("dashboard-off");
       Assert(!OverlayEnabled&&toggle.IsChecked==false&&board.ActualHeight>500,"overlay off retains lane analysis");
       toggle.IsChecked=true;
       toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
       Shot("dashboard-on");
       Assert(OverlayEnabled&&ReadOverlaySetting(path,2),"toggle on persists across screens");
       Assert(board.Visibility==Visibility.Visible&&Get<Viewbox>("MapZoom")==null&&Txt("LaneTitle").Text==title&&
           clock.Time(Now)==289&&oldLane==lane&&mapTargets.SequenceEqual(pins),"fixed lane board and match state");
       Assert(pos.Equals(new Point(win.Left,win.Top))&&size==new Size(win.Width,win.Height),"no window move");
       bool handled=false;
       Handle(IntPtr.Zero,0x0312,new IntPtr(83),IntPtr.Zero,ref handled);
       Assert(handled&&!OverlayEnabled&&toggle.IsChecked==false&&!ReadOverlaySetting(path,1),"F10 off persists");
       Btn("PreviewOverlay").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
       Shot("overlay-preview");
       Assert(Blocking&&Get<StackPanel>("OverlayPane").Visibility==Visibility.Visible&&
           ((TextBlock)previewCard.FindName("Time")).Text=="04:49"&&!showOnGame,"preview without enabling");
       ClosePanel();
       mini=true;
       Handle(IntPtr.Zero,0x0312,new IntPtr(83),IntPtr.Zero,ref handled);
       Assert(mini&&showOnGame&&!OverlayEnabled&&ReadOverlaySetting(path,2),"mini window remains open");
       mini=false;
       File.WriteAllText(path,"broken");
       Assert(ReadOverlaySetting(path,1)&&!ReadOverlaySetting(path,2),"bad preference fallback");
       Console.WriteLine("Fixed dashboard, preview, overlay toggle, Ctrl+F10 and saved preference passed");
     }finally{
       overlaySettingFile=null;
       if(File.Exists(path))File.Delete(path);
       if(Directory.Exists(folder))Directory.Delete(folder);
       mini=false;SetOverlay(initial);Reset();
     }
   }
   void CheckOverlay(){
     CreateOverlay();
     SetOverlay(true);
     Assert(!OverlayEnabled,"no recommendations before lock");
     var client=new System.Drawing.Rectangle(0,0,1920,1080);
     var pos=new OverlayLayout(client,initialMap);
     CheckHeroCoach(pos);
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
     Assert(layer.Children.Count==0,"the bridge countdown must not draw unconfirmed pins");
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
     Assert(!showingRisk&&layer.Children.Count==0&&!((TextBlock)liveCard.FindName("Action")).Text.Contains("후퇴"),
         "clearing danger does not restore missing bridge icons");
     clock.Set(300,true,Now);Render(true);PaintOverlay(300,true);
     Assert(((TextBlock)liveCard.FindName("Left")).Text=="01:00 후","new goal");
     clock.Set(48,true,Now);manualCash=true;balance=844;Render(true);PaintOverlay(48,true);
     Assert(((TextBlock)liveCard.FindName("Action")).Text.Contains("상점")&&mapTargets[0]==Shops[1],"shop marker matches guidance");
     balance=44;Render(true);PaintOverlay(48,true);
     Assert(!((TextBlock)liveCard.FindName("Action")).Text.Contains("상점")&&mapTargets[0]==Crossings[1],"purchase cleared");
     manualCash=false;
     mini=true;Assert(!OverlayEnabled,"no mini overlap");mini=false;
     SetOverlay(false);Assert(!OverlayEnabled,"toggle hides game overlay");
     clock.Reset();clock.Observe(50,Now-8,true);clock.Observe(51,Now-7,true);
     SetOverlay(true);Assert(clock.Synced&&!OverlayEnabled,"lost auto clock hides overlay");
     Reset();tracking=true;SetOverlay(System.Windows.Forms.Screen.AllScreens.Length==1);
     Console.WriteLine("Unified dashboard and overlay, targets, timer, wallet and warnings passed");
   }
   // Optional public screenshot fixtures (not distributed). Compare the
   // same crop before and after drawing just the slot layer.
   void CheckSlotFrame(int height,bool reverse){
     string stem="slots-"+height;
     if(!File.Exists(stem+".jpg"))return;
     using(var source=new System.Drawing.Bitmap(stem+".jpg")){
        var bounds=new System.Drawing.Rectangle(0,0,source.Width,source.Height);
        var layout=new OverlayLayout(bounds,initialMap);
        Assert(source.Height==height,"slot fixture dimensions");
        PositionOverlay(layout,1);
        using(var crop=source.Clone(layout.Map,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
           int side=Movement.YellowSide(crop);
           Assert(side==(reverse?1:0),"recognize fixture direction");
           for(int i=0;i<8;i++)See(new ViewFrame{Flip=side},Now);
           Assert(flipped==reverse,"orient slots from minimap");
           Render(true);
           PaintOverlay(480,true);
           Assert(overlayPins.Children.Count==0,"isolate slot marks");
           OverlayShot(stem,ViewFrame.From(crop));
           using(var output=new System.Drawing.Bitmap(stem+".png"))
           using(var marked=output.Clone(new System.Drawing.Rectangle(layout.Map.Left-layout.Bounds.Left,
                   layout.Map.Top-layout.Bounds.Top,layout.Map.Width,layout.Map.Height),System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
              Assert(Movement.YellowSide(marked)==side,"slot colors preserve yellow side");
              Assert(Player.Locate(marked)==Player.Locate(crop),"slot colors preserve player marker");
              Assert(Visitors.Find(marked).Length==Visitors.Find(crop).Length,"slot colors preserve enemy count");
              int waveMask=Waves.Find(crop);
              Assert(waveMask==(height==1080?6:4)&&Waves.Find(marked)==waveMask,"slot colors preserve visible waves "+height+" "+waveMask);
              Console.WriteLine(stem+" orientation, player and enemy checks passed");
           }
        }
     }
   }
   void CheckSlots(){
     SetOverlay(true);
     var layer=Get<Canvas>("SlotSites");
     Action<string> click=id=>Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     Action<int> at=t=>{clock.Set(t,false,Now);Render(true);PaintOverlay(t,true);};
     Func<Canvas,int,Point> center=(canvas,i)=>{
        var g=(Grid)canvas.Children[i];
        return canvas.RenderTransform.Transform(new Point(Canvas.GetLeft(g)+g.Width/2,Canvas.GetTop(g)+g.Height/2));
     };
     Assert(layer.Children.Count==11&&overlaySlots.Children.Count==11,"one marker per slot site");
     Assert(!overlaySlots.IsHitTestVisible&&layer.Children.Cast<Grid>().All(g=>g.ToolTip!=null&&g.Width<=14),"small markers, tips only on dashboard");
     at(449);
     Assert(layer.Visibility==Visibility.Collapsed&&overlaySlots.Visibility==Visibility.Collapsed,"before preview");
     click("Slots");PaintOverlay(449,true);
     Assert(layer.Visibility==Visibility.Visible&&overlaySlots.Visibility==Visibility.Visible,"always on");
     click("Slots");at(480);
     Assert(layer.Visibility==Visibility.Collapsed&&overlaySlots.Visibility==Visibility.Collapsed,"slots only off");
     click("Slots");at(450);
     Assert(layer.Visibility==Visibility.Visible&&overlaySlots.Visibility==Visibility.Visible,"preview without a lane lock");
     PaintOverlay(450,false);Assert(overlaySlots.Visibility==Visibility.Collapsed,"stale overlay has no slots");
     at(480);
     Assert((center(layer,0)-new Point(273,247)).Length<3,"bell tower on yellow-left map");
     click("Flip");PaintOverlay(480,true);
     Assert((center(layer,0)-new Point(155,178)).Length<3,"bell tower on yellow-right map");
     for(int i=0;i<slotSites.Length;i++){
        Assert(center(layer,i)==center(overlaySlots,i),"matching overlay position");
        for(int j=0;j<i;j++)Assert((center(layer,i)-center(layer,j)).Length>14,"slot sites stay separate");
     }
     click("Flip");click("Track");
     for(int i=0;i<4;i++)See(new ViewFrame{Flip=1},Now);
     at(480);Assert((center(overlaySlots,0)-new Point(155,178)).Length<3,"automatic rotation");
     for(int i=0;i<8;i++)See(new ViewFrame{Flip=0},Now);
     at(480);Assert(!flipped,"automatic return");
     click("Pins");PaintOverlay(480,true);
     Assert(!Btn("Slots").IsEnabled&&layer.Visibility==Visibility.Collapsed&&overlaySlots.Visibility==Visibility.Collapsed,"global hide");
     click("Pins");manualPin=new Point(200,210);currentDest="";at(480);
     Assert(overlayPins.Children.Count==3&&overlaySlots.Visibility==Visibility.Visible,"keep manual pin above slots");
     manualPin=null;currentDest="";tracking=false;
     latestMap=new RenderTargetBitmap(530,530,96,96,PixelFormats.Pbgra32);mapH=1080;goodTime=Now;
     movement.AlertUntil=Now+5;at(480);
     Assert(layer.Visibility==Visibility.Collapsed&&overlaySlots.Visibility==Visibility.Collapsed,"warning hides slots");
     movement.AlertUntil=-100;at(1210);
     Assert(layer.Visibility==Visibility.Visible&&overlaySlots.Visibility==Visibility.Visible,"slots return after warning and stay late");
     Reset();SetOverlay(false);lane=0;clock.Set(480,true,Now);Render(true);
     Assert(layer.Visibility==Visibility.Visible&&!OverlayEnabled,"dashboard only");
     Shot("slots-dashboard");SetOverlay(true);Render(true);PaintOverlay(480,true);OverlayShot("slots-overlay",diagram);
     tracking=true;lane=1;Reset();at(480);
     CheckSlotFrame(1080,false);CheckSlotFrame(1440,true);
     if(flipped)click("Flip");
     click("Track");
     PositionOverlay(new OverlayLayout(new System.Drawing.Rectangle(0,0,1920,1080),initialMap),1);
     Reset();SetOverlay(System.Windows.Forms.Screen.AllScreens.Length==1);
     Assert(layer.Visibility==Visibility.Collapsed,"reset preview");
     Console.WriteLine("Slot sites: time, size, directions, warnings, pins and modes passed");
   }
   void CheckObjectives(){
     Assert(QuickSetting.Parse("\"citadel_quickbuy_auto_buy_default\" \"1\"")==true&&
        QuickSetting.Parse("citadel_quickbuy_auto_buy_default = false")==false&&QuickSetting.Parse("")==null,"saved setting");
     var bag=new System.Collections.Generic.HashSet<string>{"3331811235","3077079169","380806748"};
     Assert(new PurchaseGoal(ShopBook.ById["2152872419"],bag).Price==800,"two components");
     Assert(new PurchaseGoal(ShopBook.ById["915014646"],bag).Price==4800,"nested component");
     bag.Add("3261353684");
     Assert(new PurchaseGoal(ShopBook.ById["915014646"],bag).Price==3200,"no double discount");
     savedAuto=false;ChooseShop(ShopMode.Game);Assert(!FollowQueue,"respect disabled setting");
     savedAuto=true;ChooseShop(ShopMode.Game);Assert(FollowQueue&&Waiting,"wait for queue");
     var item=new PurchaseGoal(ShopBook.ById["84321454"],bag);
     AcceptShop(item,shopEpoch,Now);Assert(Waiting,"ignore isolated detection");
     AcceptShop(item,shopEpoch,Now);Assert(goalCost==1600&&!Waiting,"queue price");
     bag.Add("1998374645");
     var target=new PurchaseGoal(ShopBook.ById["2121044373"],bag);
     int old=shopEpoch;
     AcceptShop(target,old,Now);AcceptShop(target,old,Now);
     Assert(goalCost==2400&&GoalName==target.Item.Name,"advance queue");
     clock.Set(702,true,Now);SetOverlay(true);Consider(1910,Now);Consider(1910,Now);Render(true);
     Assert(Txt("Buy").Text.Contains("490"),"balance vs upgrade price");
     Assert(RiftReader.Opening("불안정한 균열이 열립니다...")&&RiftReader.Opening("An unstable rift is opening...")&&
         !RiftReader.Opening("균열 점령 완료"),"opening notices");
     Assert(rift.Earliest==680&&rift.Latest==800,"opening range");
     Assert(!rift.Reading(true,700,1)&&!rift.Reading(false,701,1.5),"reject stray banner");
     Assert(!rift.Reading(true,701,2)&&rift.Reading(true,702,2.6)&&rift.Open==721,"anchor first read");
     Assert(!rift.Reading(true,704,4)&&rift.Earliest==1081&&rift.Latest==1201,"dedup and next range");
     Assert(rift.Near(721)&&!rift.Near(750),"rift expires");
     Render(true);PaintOverlay(702,true);
     Assert(((TextBlock)liveCard.FindName("Left")).Text.Contains("19")&&((TextBlock)liveCard.FindName("Goal")).Text.Contains("12:01"),"rift and countdown");
     Assert(((TextBlock)liveCard.FindName("Cash")).Text.Contains("탱크버스터")&&mapTargets.Length==0,"price in overlay, no invented side");
     OverlayShot("rift-countdown",diagram);Shot("rift-dashboard");
     ChooseShop(ShopMode.Manual,ShopBook.ById["84321454"]);AcceptShop(target,old,Now);
     Assert(goalCost==1600,"late queue result ignored");
     Modal("ShopPane","구매 목표");ShopLabels();PaintPlan();Get<TextBox>("ShopQuery").Text="탱크버스터";Choices();
     Assert(Get<StackPanel>("Choices").Children.Count==1,"search item");Shot("shop-search");ClosePanel();
     Get<TextBox>("ShopQuery").Text="";SetOverlay(false);ChooseShop(ShopMode.Manual);savedAuto=null;
     Reset();Assert(rift.Open<0,"clear rift on reset");
     Console.WriteLine("Rift, auto-buy queue, component pricing and manual override passed");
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
        CheckBuildGuide();CheckHeroGuide();CheckLaneAnalysis();CheckLanePanel();CheckUltimateEye();CheckUltimateTracker();CheckTopBar();
        CheckStats();CheckBrokerTiming();CheckBrokerRates();CheckLaneBroker();CheckRoleActions();
        CheckMapLayout();CheckCounterCoach();CheckSkillCounters();CheckPatchNotes();CheckDraftRead();CheckDraft();CheckBrokerDraft();CheckDraftRefresh();
        CheckDraftRewards();CheckDraftEnhanced();CheckDraftCombinations();CheckDraftBonusIcons();CheckDraftHover();CheckBrokerRecovery();CheckDraftPrompt();CheckLiveBridgePins();
        CheckMapBuffers();CheckScanBudget();CheckModeRead();CheckMatchModes();CheckMatchHome();CheckBrawlCoach();CheckBrawlHud();CheckBrawlRematch();CheckBrokerContrast();CheckBrawlPreparation();CheckInvestment();
        ChooseShop(ShopMode.Manual);
        CheckOverlay();
        CheckUnifiedView();
        CheckSlots();
        CheckWaves();
        CheckFarming();
        CheckFocusClock();
        Assert(ShopBook.All.Length>=150&&ShopBook.All.All(i=>i.Features!=null),"catalog and features paired");
        CheckObjectives();
        CheckNewFeatures();CheckGuide();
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
                   var q=new QuickBuy(img,h).Read();
                   var queues=new System.Collections.Generic.Dictionary<string,string>{
                       {"1036","84321454/1600"},{"1539","1804594021/3200"},{"1737","1235347618/1600"},
                       {"2727","968099481/800"},{"2849","1193964439/3200"},{"Y203","787198704/2400"},
                       {"Y209","1998374645/800"},{"Y210","2121044373/2400"}};
                   string expected;queues.TryGetValue(Path.GetFileName(f).Split('-')[0],out expected);
                   Assert((q==null?null:q.Item.Id+"/"+q.Price)==expected,"quickbuy fixture "+f);
                   if(q!=null)Console.WriteLine("Queue "+Path.GetFileName(f)+" "+q.Item.English+" "+q.Price);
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
        sample.ChangeOverlay(true);Assert(sample.showOnGame,"overlay enabled");
        sample.ChangeOverlay(false);Assert(!sample.showOnGame,"overlay disabled");
        Console.WriteLine("Native overlay flags 0x{0:X} Ctrl+F10 {1}",flags,sample.hotOverlay);
        Console.WriteLine("Bounds {0} {1} {2} {3} shortCuts {4} {5}",sample.win.Left,sample.win.Top,sample.win.Width,sample.win.Height,sample.hotMini,sample.hotPlay);
        sample.win.Close();
        }
        overlay.Close();
        Console.WriteLine("All tests passed");
     } catch(Exception e){Console.WriteLine(e); Environment.ExitCode=1;}
   }
 }
}

