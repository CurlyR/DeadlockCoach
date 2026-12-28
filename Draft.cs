using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 partial class Coach {
    readonly Dictionary<uint,DraftItem> draftItems=new Dictionary<uint,DraftItem>();
    readonly HashSet<uint> brokerDraftIds=new HashSet<uint>();
    readonly Dictionary<string,uint> draftNames=new Dictionary<string,uint>();
    readonly List<uint> draftChoices=new List<uint>();
    readonly HashSet<uint> draftUp=new HashSet<uint>();
    ComboBox draftHero,draftMode;
    TextBlock draftStamp,draftHeading,draftHint,draftCount;
    TextBox draftQuery;
    Button draftRefresh;
    Button[] draftTabs=new Button[7];
    readonly Dictionary<uint,Button> draftButtons=new Dictionary<uint,Button>();
    WrapPanel draftList,draftCards;
    ScrollViewer draftScroll;
    int draftTier;
    bool draftEditing,draftHeld;
    string DraftPref{get{return System.IO.Path.Combine(profileFolder,"draft-detect.txt");}}
    bool draftPrefError=false;
    void SaveDraftPref(){
#if !TEST
        try{
            System.IO.Directory.CreateDirectory(profileFolder);
            System.IO.File.WriteAllText(DraftPref,draftMode.SelectedIndex==2?"off":"auto");
            draftPrefError=false;
        }catch(Exception){draftPrefError=true;}
#endif
    }
    int draftHeroId;
    bool BrowsingDraft{get{return Blocking?Get<StackPanel>("DraftPane").Visibility==Visibility.Visible:DraftActive;}}
    readonly StackPanel draftContent=new StackPanel();
    int DraftHeroId{get{return draftHero.SelectedIndex>0&&draftHero.SelectedIndex<=builds.Count?builds[draftHero.SelectedIndex-1].Id:
            draftHero.SelectedIndex==0&&CurrentHero!=null?CurrentHero.Id:0;}}
    static ComboBox DraftCombo(){
        return new ComboBox{Height=40,Padding=new Thickness(10,3,5,3),Margin=new Thickness(3,0,12,0),
            FontSize=16,VerticalContentAlignment=VerticalAlignment.Center,MaxDropDownHeight=400,Foreground=B("132325")};
    }
    void InitDraft(){
        foreach(string line in ResourceText("draft-items.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            var item=new DraftItem(line);draftItems.Add(item.Id,item);
        }
        foreach(var item in brokerItems){brokerDraftIds.Add(item.Id);draftItems.Add(item.Id,new DraftItem(item));}
        foreach(var item in draftItems.Values)foreach(string name in new[]{item.Name,item.English}){
            string key=DraftReader.Key(name);
            uint old;
            draftNames[key]=draftNames.TryGetValue(key,out old)&&old!=item.Id?0:item.Id;
        }
        LoadDraftStats();
        Bind("DraftBtn",OpenDraft);
        var pane=draftContent;Get<StackPanel>("DraftPane").Children.Add(pane);
        var top=Row(78,219,102,201,162,-1,114);top.Height=58;
        Add(top,Text("내 영웅",16,grey),0);
        draftHero=DraftCombo();draftHero.Items.Add("자동 인식");foreach(var h in builds)draftHero.Items.Add(h.Korean);
        draftHero.Items.Add("전체 영웅");draftHero.SelectedIndex=0;Add(top,draftHero,1);
        Add(top,Text("경기 모드",16,grey),2);
        draftMode=DraftCombo();
        foreach(var s in new[]{"자동 구분","난투 고정","모드 인식 끔","일반전 고정","랭크전 고정"})draftMode.Items.Add(s);
        draftMode.SelectedIndex=0;
#if !TEST
        try{
            if(System.IO.File.Exists(DraftPref)&&new System.IO.FileInfo(DraftPref).Length<=16&&System.IO.File.ReadAllText(DraftPref).Trim()=="off")
                draftMode.SelectedIndex=2;
        }catch(Exception){}
#endif
        draftMode.ToolTip="상단 모드 설정과 함께 바뀌어요.\n자동 구분은 매치 찾기와 게임 화면을 확인해요.";
        Add(top,draftMode,3);
        var enemies=CounterButton("카운터 설정  →",OpenCounters);enemies.Height=40;enemies.Foreground=gold;Add(top,enemies,4);
        draftStamp=Text("",15,grey);draftStamp.HorizontalAlignment=HorizontalAlignment.Right;draftStamp.Margin=new Thickness(0,0,12,0);
        Add(top,draftStamp,5);draftRefresh=CounterButton("",()=>RefreshDraft(true));draftRefresh.Height=40;Add(top,draftRefresh,6);
        pane.Children.Add(top);InitBrawlPlan(pane);
        var label=Row(-1,164,131);label.Height=50;
        draftHeading=Text("",18,white,true);Add(label,draftHeading,0);
        Add(label,CounterButton("화면으로 돌아가기",delegate{draftEditing=false;ApplyDraft(liveDraft);}),1);
        Add(label,CounterButton("후보 지우기",delegate{draftEditing=false;DropDraftSignal();ApplyDraft(null);}),2);
        pane.Children.Add(label);
        draftCards=new WrapPanel{Height=222};pane.Children.Add(draftCards);
        draftHint=Text("",15,gold);draftHint.Height=39;pane.Children.Add(draftHint);
        var bar=Row(146,334,92,-1,120);bar.Height=54;
        Add(bar,Text("직접 고르기",18,green,true),0);
        draftQuery=new TextBox{Style=(Style)win.FindResource("Field"),Height=41,MaxLength=48,ToolTip="한글이나 영문 아이템 이름으로 검색"};
        Add(bar,draftQuery,1);
        Add(bar,CounterButton("지우기",delegate{draftQuery.Clear();draftQuery.Focus();}),2);
        var tabs=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=7};
        for(int i=0;i<7;i++){
            int n=i;
            draftTabs[i]=CounterButton(new[]{"전체","T1","T2","T3","T4","전설","브로커"}[n],delegate{
                draftTier=n;draftScroll.ScrollToTop();PaintDraftList();
            });
            tabs.Children.Add(draftTabs[i]);
        }
        Add(bar,tabs,3);draftCount=Text("",15,grey);draftCount.HorizontalAlignment=HorizontalAlignment.Right;Add(bar,draftCount,4);pane.Children.Add(bar);
        draftList=new WrapPanel();
        draftScroll=new ScrollViewer{Content=draftList,Height=173,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false};
        pane.Children.Add(draftScroll);
        var footer=Text("카운터 적합도 우선  ·  같은 등급에서는 추가 지급 수 우선  ·  보정 승률 80% + 획득 비중 20%  ·  표본 부족 시 전체 난투 자료 사용  ·  50건 미만 등급 보류",15,grey);
        footer.Height=38;footer.ToolTip=GradeHelp;pane.Children.Add(footer);
        draftQuery.TextChanged+=delegate{draftScroll.ScrollToTop();PaintDraftList();};
        draftHero.SelectionChanged+=delegate{
            heroEpoch++;
            if(DraftActive&&draftHero.SelectedIndex==0)ForgetHero();
            ShowSkillReminder(24);RefreshHeroBadge(Now);PaintDraft();
        };
        draftMode.SelectionChanged+=delegate{
            if(returningHome)return;
            SaveDraftPref();ChangeModeSetting();
            if(!draftEditing)ApplyDraft(null);else PaintDraft();

        };
        DraftStamp();
    }
    void OpenDraft(){
        if(DraftActive){if(Blocking)ClosePanel();}
        else Modal("DraftPane","길거리 난투  ·  아이템 추천");
        PaintDraft();RefreshDraft(false);
    }
    void ResetDraft(){
        DropDraftSignal();draftEditing=false;ResetBrawlPlan();
        draftHero.SelectedIndex=0;
        ApplyDraft(null);miniRecommendation="";
    }
    void ChangeDraft(uint id){
        if(reviewManual){draftEditing=false;ApplyDraft(null);}
        if(!draftChoices.Remove(id)){
            if(draftChoices.Count>=4){draftHint.Text="기존 후보 하나를 눌러 제외한 뒤 추가하세요. 최대 4개까지 비교할 수 있어요.";return;}
            draftChoices.Add(id);
        }else draftUp.Remove(id);
        draftEditing=draftChoices.Count>0;draftHeld=draftArc=false;PaintDraft();
    }
    void ApplyDraft(DraftRead read){
        reviewManual=false;sourceDraft=read;draftHeld=false;draftArc=read!=null&&read.Arc;draftChoices.Clear();draftUp.Clear();
        if(read!=null)for(int i=0;i<read.Ids.Length;i++){
            draftChoices.Add(read.Ids[i]);if(read.Enhanced[i])draftUp.Add(read.Ids[i]);
        }
        if(BrowsingDraft)PaintDraft();
    }
    Figure DraftFigure(uint id,bool up,int hero){
        return draftStats.Stat(hero,id,up)??draftStats.Stat(0,id,up);
    }
    string DraftWho(int hero){return hero==0?"전체 영웅":builds.First(h=>h.Id==hero).Korean;}
    void PaintDraft(){
        int hero=draftHeroId=DraftHeroId;
        PaintSkills(hero);
        DraftStamp();
        string source=CheckingOffers?"새 후보 확인 중":draftEditing?"직접 선택":draftHeld?"직전 후보":liveDraft!=null?"화면 확인":"선택 대기";
        draftHeading.Text=DraftWho(hero)+"     ·     "+source+"    "+draftChoices.Count+" / 4     ·     "+
            (counterFocus>=0?"상황  "+threatNames[counterFocus]:counterEnemies.Count>0?"상대  "+String.Join(" · ",counterEnemies.Select(DraftWho)):"상대를 고르면 대응 효과를 우선해요");
        draftCards.Children.Clear();
        var advice=PickDraft(draftChoices,draftUp.Contains,hero,sourceDraft);
        uint best=advice.Id;
        string choice=PickLine(advice,draftChoices,draftArc);
        miniRecommendation=CheckingOffers?"새 후보 확인 중":choice==""||draftHeld?"":"추천   "+choice;
        if(CheckingOffers)draftHeading.Foreground=gold;
        else if(choice!=""){
            draftHeading.Text=(draftHeld?"직전 후보":draftEditing?"직접 비교":liveDraft!=null&&liveDraft.Broker?"브로커 추천":"추천")+"     "+choice+"       ·       "+advice.Reason+
                "       ·       "+draftItems[best].Tip;
            draftHeading.Foreground=draftHeld?grey:green;
        }else draftHeading.Foreground=white;
        draftHeading.TextTrimming=TextTrimming.CharacterEllipsis;
        string bonus=CheckingOffers||best==0?"":BonusLine(Bundle(sourceDraft,best));
        draftHeading.ToolTip=draftHeading.Text+(bonus==""?"":"\n"+bonus);
        int count=Math.Max(3,draftChoices.Count);
        for(int i=0;i<count;i++){
            uint id=!CheckingOffers&&i<draftChoices.Count?draftChoices[i]:0;
            double width=count==3?457:341;
            var body=new StackPanel();
            if(id==0){
                var step=Text("후보 "+(i+1),18,grey,true);step.Margin=new Thickness(0,46,0,8);
                step.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(step);
                var help=Text(CheckingOffers?"화면에서 후보를 다시 확인하고 있어요":"아래 목록에서 게임에 뜬 아이템을 고르세요",15,grey);
                help.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(help);
            }else{
                bool up=draftUp.Contains(id);
                var extras=Bundle(sourceDraft,id);
                var item=draftItems[id];var f=DraftFigure(id,up,advice.Cohort);
                bool fallback=advice.Cohort==0&&f!=null;
                var heading=Row(-1,77);heading.Height=34;
                var title=Text(DraftPosition(i,draftArc)+"   "+item.Name+RewardSuffix(up,extras),item.Name.Length>11?16:19,white,true);
                Add(heading,new Viewbox{HorizontalAlignment=HorizontalAlignment.Left,StretchDirection=StretchDirection.DownOnly,Child=title},0);
                string grade=f==null?"—":f.Grade;
                var rank=Text((best==id?(draftHeld?"직전  ":"추천  "):"")+grade,18,best==id?green:GradeBrush(f),true);
                rank.HorizontalAlignment=HorizontalAlignment.Right;rank.ToolTip=f==null?"집계 없음":f.Tooltip;
                Add(heading,rank,1);body.Children.Add(heading);
                var numbers=Text(f==null?"이 유형의 난투 자료 없음":(fallback?"전체  ":"")+"승 "+f.Rate+"   비중 "+f.Pick+"   ·   "+f.Count.ToString("N0")+"건",count==4?14:16,green,true);
                numbers.ToolTip="같은 영웅·단계·강화 여부의 전체 획득 중 비중이에요. 영웅 자료가 없으면 전체 기준으로 표시해요.";
                numbers.Height=30;body.Children.Add(numbers);
                var tip=Text(item.Tip,15,white);tip.Height=45;tip.TextWrapping=TextWrapping.Wrap;body.Children.Add(tip);
                uint counter=DraftResponse(id,extras);
                string reason=CounterReason(counter);
                string extraLine=BonusLine(extras);
                string info=item.Type+"   ·   "+item.Label;
                string detail=info+"   ·   "+item.English;
                if(extraLine!="")detail+="\n"+extraLine;
                foreach(var extra in extras)if(extra.Id!=0)
                    detail+="\n"+draftItems[extra.Id].Name+" · "+draftItems[extra.Id].Tip;
                if(reason!="")detail+="\n"+(counter==id?"":"추가 지급 "+draftItems[counter].Name+" · ")+reason;
                title.ToolTip=detail;
                var fit=Text(extraLine!=""?extraLine:info+(reason==""?"":"     /     "+CounterKind(id)+" 대응"),
                    14,extraLine==""&&reason==""?grey:gold);
                fit.TextTrimming=TextTrimming.CharacterEllipsis;fit.ToolTip=detail;fit.Height=31;body.Children.Add(fit);
                var actions=Row(-1,90);actions.Height=45;
                var upgrade=CounterButton(up?"강화형  ✓":"기본형  ⇄  강화",delegate{
                    draftEditing=true;draftHeld=false;if(!draftUp.Remove(id))draftUp.Add(id);PaintDraft();
                });
                upgrade.IsEnabled=item.Tier!=6;
                if(up)upgrade.Foreground=gold;
                Add(actions,upgrade,0);Add(actions,CounterButton("제외",()=>ChangeDraft(id)),1);body.Children.Add(actions);
            }
            draftCards.Children.Add(new Border{Width=width,Height=214,Margin=new Thickness(3),Padding=new Thickness(14,11,14,9),
                CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(1),Background=B(id!=0&&id==best?"19352F":"101D20"),
                BorderBrush=id!=0&&id==best?green:rule,Child=body});
        }
        draftHint.Text=draftPrefError?"인식 설정을 저장하지 못해 이번 실행에만 적용해요.":
            CheckingOffers?"후보의 이름과 위치를 다시 확인하고 있어요.":
            draftHeld&&!draftEditing?"창을 바꾸기 전의 후보입니다. 게임으로 돌아가면 현재 화면을 다시 읽어요.":
            draftEditing?"직접 비교 중이에요. 게임에서 새 후보가 확인되면 자동으로 바뀝니다. 지금 돌아가려면 화면으로 돌아가기를 누르세요.":
            !hudOn?"화면 인식이 꺼져 있어요. 아래에서 직접 후보를 고르세요.":
            draftMode.SelectedIndex==2?"모드 인식 끔  ·  아래에서 직접 비교할 수 있어요.":
            draftMode.SelectedIndex>=3?"일반전·랭크전 고정 중  ·  난투를 시작하려면 자동 구분으로 바꾸세요.":
            liveDraft!=null?(draftArc?"게임 화면의 왼쪽 · 위쪽 · 오른쪽 순서예요.":"왼쪽부터 순서대로 표시해요."):
            draftMode.SelectedIndex==1?"난투 고정 중  ·  경기 종료를 확인하면 자동 구분으로 돌아가요.":
            "난투에서 아이템 후보 3~4개를 읽으면 순서대로 비교해요. 읽히지 않으면 아래에서 직접 골라보세요.";
        PaintDraftList();
    }
    void PaintDraftList(){
        var key=BuildHero.Normalize(draftQuery.Text);
        for(int i=0;i<7;i++)CounterSelected(draftTabs[i],draftTier==i);
        draftList.Children.Clear();
        var list=draftItems.Values.Where(it=>(draftTier==0||draftTier==it.Tier)&&
            (BuildHero.Normalize(it.Name).Contains(key)||BuildHero.Normalize(it.English).Contains(key))).OrderBy(it=>it.Name);
        foreach(var item in list){
            Button b;
            if(!draftButtons.TryGetValue(item.Id,out b)){
                b=CounterButton(item.Name,()=>ChangeDraft(item.Id));b.Width=164;b.Height=38;b.FontSize=item.Name.Length>=10?13:15;
                b.ToolTip=item.English+"  ·  "+item.Label+"\n"+item.Tip;
                draftButtons.Add(item.Id,b);
            }
            CounterSelected(b,draftChoices.Contains(item.Id));draftList.Children.Add(b);
        }
        draftCount.Text="검색  "+draftList.Children.Count+"개";
    }
 }
}
