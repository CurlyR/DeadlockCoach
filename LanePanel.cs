using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LaneCoach {
 partial class Coach {
    static readonly string[] laneNames={"나","아군","상대 1","상대 2"};
    static readonly Brush foeBrush=B("FFAD91");
    readonly int[] lanePicks=new int[4];
    readonly Button[] laneCards=new Button[4],pickSlots=new Button[4];
    readonly TextBlock[] laneLines=new TextBlock[3],laneTitles=new TextBlock[3];
    static readonly string[] laneLabels={"구도","공격","주의"};
    int laneAutoSelf,pickIndex;
    LaneAnalysis laneBook;
    LanePlan lanePlan;
    string laneKey;
    TextBox laneSearch;
    WrapPanel laneRoster;
    TextBlock pickStatus;
    Button unpick;
    bool PickingLane {get{return Blocking&&Get<StackPanel>("LanePickPane").Visibility==Visibility.Visible;}}
    int LaneId(int i){return lanePicks[i]!=0?lanePicks[i]:i==0?laneAutoSelf:laneDetected[i];}
    string LaneName(int id){return id==0?"":builds.First(h=>h.Id==id).Korean;}
    bool LaneOccupied(int id,int except){
        for(int i=0;i<4;i++)if(i!=except&&LaneId(i)==id)return true;
        return false;
    }
    void InitLanePanel(){
        laneBook=new LaneAnalysis(ResourceText("lane-profiles.tsv"),builds);
        for(int i=0;i<4;i++){
            int slot=i;
            var b=laneCards[i]=CounterButton("",()=>OpenLanePick(slot));
            b.Margin=new Thickness(0,i%2==1?10:0,0,0);
            b.Height=132;b.Padding=new Thickness(10,3,10,3);
            Get<StackPanel>(i<2?"LaneAllies":"LaneFoes").Children.Add(b);
        }
        var lines=Get<StackPanel>("LanePlanBody");
        for(int i=0;i<3;i++){
            var row=Row(62,-1);row.Height=48;
            laneTitles[i]=Text(laneLabels[i],16,i==0?gold:i==1?green:foeBrush,true);
            Add(row,laneTitles[i],0);
            var line=laneLines[i]=Text("",17,white);
            line.TextWrapping=TextWrapping.Wrap;line.LineHeight=22;
            Add(row,line,1);
            lines.Children.Add(new Border{BorderBrush=rule,BorderThickness=new Thickness(0,1,0,0),Child=row});
        }
        Bind("LaneClear",()=>{ResetLanePicks();PaintLanePanel(last);});
        Bind("LaneImport",delegate{
            if(!CanImportLane())return;
            for(int i=0;i<counterEnemies.Count;i++)lanePicks[2+i]=counterEnemies[i];
            PaintLanePanel(last);
        });
        Bind("FindSnack",delegate{PeekSnack();PaintLanePanel(clock.Time(Now));});
        InitLanePicker();InitTopBar();
    }
    void ResetLanePicks(){
        Array.Clear(lanePicks,0,lanePicks.Length);
        laneAutoSelf=0;Array.Clear(laneDetected,0,4);laneKey=null;lanePlan=null;
        if(PickingLane)ClosePanel();
    }
    bool CanImportLane(){
        return manualCounters&&LaneId(2)==0&&LaneId(3)==0&&counterEnemies.Count>=1&&counterEnemies.Count<=2&&
            counterEnemies.All(id=>id!=LaneId(0)&&id!=LaneId(1));
    }
    void PaintLanePanel(int s){
        if(laneBook==null||DraftActive)return;
        var self=CurrentHero;
        if(!autoHero||!hudOn)laneAutoSelf=0;
        else if(self!=null)laneAutoSelf=self.Id;
        ProjectLane();SyncSkillEnemies(s);PaintUltimates(s);
        var hint=SnackHint(s,MapAligned);
        Txt("SnackHelp").Text=hint!=""?hint:Now<peekUntil&&!foreground?"게임으로 돌아가면 가까운 간식 후보를 찾아요.":
            hidePins?"표식 보이기를 누르면 게임에서 간식을 찾을 수 있어요.":
            "2분 30초부터 양쪽 외곽 라인 위에 뜬 초록 날개 사과를 찾아요.";
        Btn("FindSnack").IsEnabled=!hidePins;
        Btn("LaneImport").Visibility=CanImportLane()?Visibility.Visible:Visibility.Collapsed;
        bool manual=lanePicks[0]!=0;
        bool duplicate=!manual&&laneAutoSelf!=0&&LaneOccupied(laneAutoSelf,0);
        int waiting=PreviewAlly;
        var step=RoleMoment(s);
        bool afterLane=s>=480&&ClockReady;
        string key=afterLane+"/"+(int)step+"/"+waiting+"/"+BeforeStart+"/"+String.Join(",",lanePicks)+"/"+String.Join(",",laneDetected)+"/"+scanOn+"/"+laneAutoSelf+"/"+(self!=null)+"/"+(autoHero&&hudOn)+"/"+showOnGame;
        if(key==laneKey)return;
        laneKey=key;
        int n=0;
        for(int i=0;i<4;i++){
            if(LaneId(i)>0)n++;
            DrawLaneCard(i,duplicate&&LaneId(i)==laneAutoSelf);
        }
        Txt("LaneState").Text=n==4&&!duplicate?"2 대 2":n+" / 4명";
        Txt("LanePrompt").Foreground=duplicate?foeBrush:grey;
        Txt("LanePrompt").Text=duplicate?"내 영웅이 겹쳐요. 중복된 칸을 다시 선택하세요.":
            waiting>0?"예상 아군  "+LaneName(waiting)+"  ·  출발 후 교환 결과를 다시 확인해요.":
            n==4?(showOnGame?"출발 배정 기준 · 로밍 중이면 영웅을 눌러 바꾸세요.":"Ctrl+F10으로 게임 위에 상대법을 켤 수 있어요."):
            ScanEnabled?(BeforeStart?"라인 교환 대기 · 짚라인 출발 후 상대를 확인해요.":"상단 초상화 확인 중 · 빈칸은 직접 선택할 수 있어요."):"빈칸을 눌러 내 라인의 영웅을 고르세요.";
        Txt("LaneTitle").Text=step==RoleStep.None?"라인전 분석":"역할별 운영";
        if(afterLane&&!duplicate&&step==RoleStep.None)
            Txt("LanePrompt").Text="‘나’ 칸에서 영웅을 고르면 역할별 행동을 알려 드려요.";
        lanePlan=duplicate?null:laneBook.Compare(LaneId(0),LaneId(1),LaneId(2),LaneId(3));
        if(step!=RoleStep.None){
            PaintRolePanel(step);
            if(PickingLane)RefreshLanePicker();
            return;
        }
        for(int i=0;i<3;i++)laneTitles[i].Text=laneLabels[i];
        int target=lanePlan==null?0:lanePlan.Target;
        Txt("LaneTarget").Text=target!=0?(LaneId(2)==0||LaneId(3)==0?"상대   ":"먼저 노릴 상대   ")+LaneName(target):"";
        Txt("LanePlanTitle").Text=target==0?"라인전 기본기":n==4?"우리 조합 운영법":"선택한 영웅 기준";
        laneLines[0].Text=lanePlan==null?"영웅이 중복된 동안에는 기본 수칙만 보여요.":lanePlan.Comparison;
        laneLines[1].Text=lanePlan==null?"아군이 함께 쏠 수 있을 때 같은 상대를 노려요.":lanePlan.Engage;
        laneLines[2].Text=lanePlan==null?"병사를 놓칠 만큼 멀리 추격하지 마세요.":lanePlan.Caution;
        if(PickingLane)RefreshLanePicker();
    }
    void DrawLaneCard(int i,bool conflict){
        int id=LaneId(i);
        bool friendly=i<2;
        var accent=friendly?green:foeBrush;
        var b=laneCards[i];
        b.Background=B(id==0?"19292C":friendly?"193330":"322B2B");
        b.BorderBrush=conflict?danger:B(id==0?"34484A":friendly?"34574E":"5D423A");
        var body=new StackPanel{Width=300};
        var head=Row(-1,124);head.Height=31;
        string who=laneNames[i];
        if(i>0&&id!=0)who+=lanePicks[i]==0?" · 자동":" · 직접 선택";
        if(i==0&&id!=0)who+=lanePicks[0]!=0?" · 직접 선택":CurrentHero!=null?" · 자동 인식":" · 최근 인식";
        Add(head,Text(id==0?who:LaneName(id),20,id==0?accent:white,true),0);
        var role=Text(id==0?"＋ 선택":who+"   ›",14,accent,true);
        role.HorizontalAlignment=HorizontalAlignment.Right;Add(head,role,1);
        body.Children.Add(head);
        if(id==0){
            string[] tips={autoHero&&hudOn?"게임 하단 스킬로 자동 인식해요.\n직접 고를 수도 있어요.":"자동 인식이 꺼져 있어요.\n플레이할 영웅을 골라 주세요.",
                "같은 라인 아군을 고르면\n서로 이을 스킬을 알려 드려요.",
                "맞은편 영웅을 골라 강점과\n반격할 순간을 확인하세요.",
                "두 상대를 비교해 먼저 노릴 적과\n피해야 할 기술을 알려 드려요."};
            var tip=Text(tips[i],16,grey);tip.Height=74;tip.LineHeight=25;tip.TextWrapping=TextWrapping.Wrap;
            tip.Margin=new Thickness(0,8,0,0);body.Children.Add(tip);
            b.ToolTip="눌러서 "+who+" 선택";
        }else{
            var p=laneBook.Get(id);
            for(int j=0;j<2;j++){
                var row=Row(45,-1);row.Height=42;
                Add(row,Text(j==0?"강점":friendly?"연계":"약점",14,j==0?accent:gold,true),0);
                var tip=Text(j==0?p.Strength:friendly?p.Follow:p.Weakness,15,white);
                tip.TextWrapping=TextWrapping.Wrap;tip.LineHeight=21;
                Add(row,tip,1);body.Children.Add(row);
            }
            var guide=lessons[id];
            b.ToolTip=guide.Role+"   ·   "+(friendly?guide.Playing:guide.Against+SkillToolTip(id))+"\n클릭해서 영웅 변경";
        }
        b.Content=body;
    }
    void InitLanePicker(){
        var pane=Get<StackPanel>("LanePickPane");
        var slots=Row(-1,-1,-1,-1);slots.Height=62;
        for(int i=0;i<4;i++){
            int k=i;
            var b=pickSlots[i]=CounterButton("",()=>ChooseLaneSlot(k));
            Add(slots,b,i);
        }
        pane.Children.Add(slots);
        var bar=Row(-1,118,100);bar.Height=54;
        laneSearch=new TextBox{Style=(Style)win.FindResource("Field"),Height=40,MaxLength=32,FontSize=16,ToolTip="영웅 이름 · 초성 · 영문 검색"};
        Add(bar,laneSearch,0);
        unpick=CounterButton("",delegate{lanePicks[pickIndex]=0;PaintLanePanel(last);ChooseLaneSlot(pickIndex);});
        Add(bar,unpick,1);
        var done=CounterButton("완료",ClosePanel);CounterSelected(done,true);Add(bar,done,2);
        pane.Children.Add(bar);
        pickStatus=Text("",15,grey);pickStatus.Height=35;pane.Children.Add(pickStatus);
        laneRoster=new WrapPanel{Height=384};pane.Children.Add(laneRoster);
        foreach(var h in builds){
            int id=h.Id;
            var b=CounterButton(h.Korean,()=>SelectLaneHero(id));
            b.Width=105;b.Height=42;b.FontSize=14;b.Tag=h;b.ToolTip=h.English+" · "+lessons[id].Role;
            laneRoster.Children.Add(b);
        }
        laneSearch.TextChanged+=delegate{RefreshLanePicker();};
        laneSearch.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key!=Key.Enter)return;
            e.Handled=true;
            var matches=laneRoster.Children.Cast<Button>().Where(b=>b.Visibility==Visibility.Visible&&b.IsEnabled).ToArray();
            if(matches.Length==1)SelectLaneHero(((BuildHero)matches[0].Tag).Id);
        };
    }
    void OpenLanePick(int i){
        Modal("LanePickPane","라인전 영웅 선택",false);
        ChooseLaneSlot(i);
    }
    void ChooseLaneSlot(int i){
        pickIndex=i;laneSearch.Clear();RefreshLanePicker();laneSearch.Focus();
    }
    void RefreshLanePicker(){
        for(int i=0;i<4;i++){
            var b=pickSlots[i];
            b.Content=laneNames[i]+"   "+(LaneId(i)==0?"선택":LaneName(LaneId(i)));
            CounterSelected(b,i==pickIndex);
            if(i>=2)b.Foreground=foeBrush;
        }
        unpick.Content=(pickIndex==0?hudOn&&autoHero:ScanEnabled)?"자동 인식":"선택 해제";
        unpick.IsEnabled=lanePicks[pickIndex]!=0;
        var q=BuildHero.Normalize(laneSearch.Text);
        int count=0;
        foreach(Button b in laneRoster.Children){
            var hero=(BuildHero)b.Tag;
            b.Visibility=hero.Matches(q)?Visibility.Visible:Visibility.Collapsed;
            b.IsEnabled=!LaneOccupied(hero.Id,pickIndex);
            CounterSelected(b,hero.Id==LaneId(pickIndex));
            if(pickIndex>=2&&counterEnemies.Contains(hero.Id))b.Foreground=gold;
            if(b.IsEnabled&&b.Visibility==Visibility.Visible)count++;
        }
        pickStatus.Text=count==0?"선택 가능한 영웅이 없어요. 이름이나 이미 고른 칸을 확인하세요.":
            laneNames[pickIndex]+" 선택    ·    이름 또는 초성 검색    ·    "+(pickIndex>=2&&counterEnemies.Count>0?"금색은 카운터에 등록한 상대예요.":"고르면 다음 빈칸으로 이동해요.");
    }
    void SelectLaneHero(int id){
        if(!PickingLane||LaneOccupied(id,pickIndex))return;
        lanePicks[pickIndex]=id;PaintLanePanel(last);
        for(int j=1;j<4;j++){
            int i=(j+pickIndex)%4;
            if(LaneId(i)==0){ChooseLaneSlot(i);return;}
        }
        ClosePanel();
    }
 }
}
