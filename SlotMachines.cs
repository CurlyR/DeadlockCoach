using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;

namespace LaneCoach {
 partial class Coach {
    enum SlotDisplay { Auto, Always, Off }
    SlotDisplay slotDisplay;
    const int SlotPreview=450;
    // The HUD includes padding around the +/-10752 world boundary. Fit to
    // 1080p and 1440p minimaps, in the same 424-unit crop as pins and alerts.
    const double SlotCenterX=214,SlotCenterY=212,SlotScale=383.0/21504;
    static readonly RotateTransform slotTurn=new RotateTransform(180,SlotCenterX,SlotCenterY);
    // The centre of a HUD glyph is offset slightly from the world anchor.
    // Use the same offsets as the native icon readers, in 424-unit coordinates.
    static readonly Transform vaultNormal=new TranslateTransform(1,2);
    static readonly Transform vaultReverse=new MatrixTransform(-1,0,0,-1,2*SlotCenterX,2*SlotCenterY-1);
    static Point GlyphPoint(Point site,bool reverse){
        return reverse?new Point(2*SlotCenterX-site.X,2*SlotCenterY-site.Y-1):new Point(site.X+1,site.Y+2);
    }
    static readonly Geometry slotCorners=Geometry.Parse(
        "M1.5 4.5 V1.5 H4.5 M9.5 1.5 H12.5 V4.5 M12.5 9.5 V12.5 H9.5 M4.5 12.5 H1.5 V9.5");
    static readonly Brush slotColor=B("DCA7FF"),slotShadow=B("E018102A");
    sealed class SlotSite {
        public readonly Point Center;
        public readonly string Tip;
        public readonly string Name;
        public SlotSite(int x,int y,string tip){
            Center=new Point(SlotCenterX+x*SlotScale,SlotCenterY-y*SlotScale);
            Tip=tip;Name=tip.Split('·')[0].Trim();
        }
    }
    // dl_midtown build 27545739, neutral_camp_vaults centers. One marker
    // per camp, independent of how many machines are present or cleared.
    static readonly SlotSite[] slotSites={
       new SlotSite(3248,-1888,"차이나타운 종탑 꼭대기 · 3대\n기계를 치면 적에게도 종소리가 들려요."),
       new SlotSite(-3264,-1600,"차고 위층 · 2대와 중형 몬스터 1마리"),
       new SlotSite(4160,2784,"극장 발코니 · 2대와 중형 몬스터 1마리"),
       new SlotSite(2208,-960,"약국 · 1대와 중형 몬스터 2마리"),
       new SlotSite(-2220,1024,"호텔 · 1대와 중형 몬스터 2마리"),
       new SlotSite(5792,-1248,"도서관 · 1대"),
       new SlotSite(-5728,1216,"라디오 방송국 · 1대"),
       new SlotSite(-5920,-1184,"부두 · 1대"),
       new SlotSite(5912,1348,"클럽 · 1대"),
       new SlotSite(-2176,3040,"광장 아래 기지 쪽 · 1대\n안개 속에서는 스태미나가 줄어요."),
       new SlotSite(-2176,2080,"광장 아래 중앙 쪽 · 1대\n안개 속에서는 스태미나가 줄어요.")
    };
    void BuildSlots(Canvas layer,bool tips){
        for(int i=0;i<slotSites.Length;i++){
            int index=i;
            var site=slotSites[index];
            var mark=new Grid{Width=14,Height=14,Background=Brushes.Transparent};
            mark.Children.Add(new Path{Data=slotCorners,Stroke=slotShadow,StrokeThickness=3});
            mark.Children.Add(new Path{Data=slotCorners,Stroke=slotColor,StrokeThickness=1.55});
            if(tips){
                mark.ToolTip="슬롯머신 · "+site.Tip;
                ToolTipService.SetInitialShowDelay(mark,180);
                mark.PreviewMouseLeftButtonDown+=(o,e)=>{
                    if(Keyboard.Modifiers!=ModifierKeys.Shift)return;
                    e.Handled=true;ToggleSlot(index);
                };
            }
            Canvas.SetLeft(mark,site.Center.X-7);
            Canvas.SetTop(mark,site.Center.Y-7);
            layer.Children.Add(mark);
        }
    }
    void InitSlots(){
        var key=Get<Path>("SlotKey");
        key.Data=slotCorners;key.Stroke=slotColor;key.StrokeThickness=1.55;
        BuildSlots(Get<Canvas>("SlotSites"),true);
        Bind("Slots",()=>{
            slotDisplay=slotDisplay==SlotDisplay.Auto?SlotDisplay.Always:
                slotDisplay==SlotDisplay.Always?SlotDisplay.Off:SlotDisplay.Auto;
            UpdateSlotLabel();
            PaintHud(clock.Time(Now));
        });
    }
    void UpdateSlotLabel(){
        Txt("SlotMode").Text=slotDisplay==SlotDisplay.Always?"슬롯머신 항상":
            slotDisplay==SlotDisplay.Off?"슬롯머신 끔":"슬롯머신 자동";
        Btn("Slots").Foreground=slotDisplay==SlotDisplay.Off?grey:slotColor;
        Get<Path>("SlotKey").Stroke=Btn("Slots").Foreground;
    }
    void PaintSlots(Canvas layer,int seconds,bool aligned){
        bool visible=aligned&&!QuietMap&&objectives.Landing(seconds)==""&&!LowHealth&&!MapSuspended&&SlotsEnabled&&!showingRisk&&returning<0&&
            (slotDisplay==SlotDisplay.Always||seconds>=SlotPreview);
        layer.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        layer.RenderTransform=flipped?vaultReverse:vaultNormal;
        if(!visible)return;
        for(int i=0;i<slotSites.Length;i++){
            int left=slotDue[i]-seconds;
            var mark=(Grid)layer.Children[i];
            bool recorded=slotDue[i]>0&&(clock.Manual||clock.Synced);
            bool pending=recorded&&left>0;
            bool ready=recorded&&left<=0;
            // Keep the transparent hit target for Shift+click cancellation.
            bool missing=seconds>=480&&(slotWatch[i].Empty||
                slotDisplay==SlotDisplay.Auto&&MapLive&&ClockMoving&&!slotWatch[i].Visible(Now));
            mark.Opacity=pending||missing?0:1;
            var corners=(Path)mark.Children[1];
            corners.Stroke=ready?Brushes.White:slotColor;
            if(layer==overlaySlots)continue;
            string tip="슬롯머신 · "+slotSites[i].Tip+"\n"+
                (pending?Stamp(slotDue[i])+(EstimatedSlot(i)?" 재생성 추정":" 재확인 예정")+" · Shift+클릭으로 취소":
                 seconds<480?"08:00 첫 등장":"모두 정리한 뒤 Shift+클릭으로 5분 기록");
            if((string)mark.ToolTip!=tip)mark.ToolTip=tip;
        }
    }
 }
}
