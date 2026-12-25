using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 sealed class BrokerItem {
    public readonly uint Id;
    public readonly int Tier;
    public readonly string Kind,Name,English,Effect,Tip,Role,Use;
    public BrokerItem(string row){
        var p=row.Split('\t');
        Tier=int.Parse(p[1]);Kind=p[2];Name=p[3];English=p[4];
        Effect=p[5];Tip=p[6];Role=p[7];Use=p[8];Id=uint.Parse(p[9]);
    }
 }

 partial class Coach {
    const string BrokerMap="https://www.reddit.com/r/DeadlockTheGame/comments/1yrdhob/all_broker_locations_christmas_2026_update/";
    readonly List<BrokerItem> brokerItems=new List<BrokerItem>();
    readonly Dictionary<uint,int> brokerTiers=new Dictionary<uint,int>();
    readonly List<BrokerItem> brokerSelected=new List<BrokerItem>();
    readonly uint[] brokerClaims=new uint[5];
    readonly Button[] brokerStages=new Button[5];
    int brokerTier=1,brokerSort;
    ComboBox brokerHero;
    TextBox brokerQuery;
    WrapPanel brokerGrid,brokerCards;
    TextBlock brokerGuide,brokerCompare;
    Button brokerUndo,brokerReset,brokerOrder;
    bool BrowsingBroker{get{return Blocking&&Get<StackPanel>("BrokerPane").Visibility==Visibility.Visible;}}
    bool BrokerClaimed(int tier){return tier>=1&&tier<=4&&brokerClaims[tier]!=0;}
    int BrokerHeroId{get{return brokerHero.SelectedIndex<=0?0:builds[brokerHero.SelectedIndex-1].Id;}}
    Figure BrokerStat(BrokerItem item){return stats.Item(BrokerHeroId,item.Id);}
    int BrokerOfferTier(uint[] ids){
        if(ids==null||ids.Length!=3||ids[0]==ids[1]||ids[1]==ids[2]||ids[0]==ids[2])return 0;
        int tier,second,third;
        return brokerTiers.TryGetValue(ids[0],out tier)&&brokerTiers.TryGetValue(ids[1],out second)&&
            brokerTiers.TryGetValue(ids[2],out third)&&tier==second&&tier==third?tier:0;
    }
    sealed class BrokerChoice {
        public int Index=-1,Hero;
        public readonly Figure[] Rates=new Figure[3];
    }
    BrokerChoice BestBroker(uint[] ids,int heroId){
        var choice=new BrokerChoice();
        if(BrokerOfferTier(ids)==0)return choice;
        // Compare the same population for all three offers, in the active
        // regular queue. A sparse hero sample changes the whole comparison.
        var book=stats;
        if(heroId>0){
            choice.Hero=heroId;
            for(int i=0;i<3;i++){
                var f=book.Item(heroId,ids[i]);
                if(f==null||f.Count<50){choice.Hero=0;break;}
                choice.Rates[i]=f;
            }
        }
        if(choice.Hero==0)for(int i=0;i<3;i++)choice.Rates[i]=book.Item(0,ids[i]);
        if(choice.Rates.Any(f=>f==null))return choice;
        // Compare exact win fractions before rounding the displayed percent.
        // Prefer more observations on a tie, then keep the first offer.
        choice.Index=0;
        for(int i=1;i<3;i++){
            var a=choice.Rates[i];var b=choice.Rates[choice.Index];
            long diff=(long)a.Wins*b.Count-(long)b.Wins*a.Count;
            if(diff>0||diff==0&&a.Count>b.Count)choice.Index=i;
        }
        return choice;
    }
    static Button BrokerButton(string title,Action act){
        var b=new Button{Content=title,Padding=new Thickness(4,3,4,3),Height=40,Margin=new Thickness(3,0,3,0),
            Background=B("203438"),BorderBrush=B("344E4C")};
        b.Click+=delegate{act();};
        return b;
    }
    void InitBroker(){
        foreach(var line in ResourceText("broker.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            var item=new BrokerItem(line);
            brokerItems.Add(item);brokerTiers.Add(item.Id,item.Tier);
        }
        Bind("BrokerBtn",()=>OpenBroker(CurrentHero??pickedHero));
        Bind("BuildBroker",()=>OpenBroker(displayHero??CurrentHero));
        var body=Get<StackPanel>("BrokerBody");
        var tools=Row(148,148,148,148,212,98,-1,72,128);
        tools.Height=54;
        for(int t=1;t<=4;t++){
            int stage=t;
            brokerStages[t]=BrokerButton("",()=>SelectBrokerTier(stage));
            Add(tools,brokerStages[t],t-1);
        }
        brokerHero=new ComboBox{Height=39,Margin=new Thickness(18,0,4,0),VerticalContentAlignment=VerticalAlignment.Center,
            Foreground=B("162628"),FontSize=16,Padding=new Thickness(8,2,4,2),MaxDropDownHeight=440};
        brokerHero.Items.Add("전체 영웅");
        foreach(var hero in builds)brokerHero.Items.Add(hero.Korean);
        brokerHero.SelectedIndex=0;
        Add(tools,brokerHero,4);
        var label=Text("아이템 검색",15,grey);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        Add(tools,label,5);
        brokerQuery=new TextBox{Style=(Style)win.FindResource("Field"),Height=40,FontSize=16,
            ToolTip="현재 단계의 한글·영문 이름이나 용도 검색   예) 손난로, 총기, 생존"};
        Add(tools,brokerQuery,6);
        Add(tools,BrokerButton("전체",delegate{brokerQuery.Clear();brokerQuery.Focus();}),7);
        var map=BrokerButton("위치 지도 ↗",delegate{
            try{Process.Start(new ProcessStartInfo(BrokerMap){UseShellExecute=true});}
            catch(System.ComponentModel.Win32Exception){brokerGuide.Text="지도를 열 수 없어요. 게임 미니맵에서 브로커의 상점 표시를 확인하세요.";}
        });
        map.ToolTip="Reddit · 히든 킹 진영 기준 예시라 방향이 다를 수 있어요.";
        map.Foreground=gold;
        Add(tools,map,8);
        body.Children.Add(tools);
        var guide=Row(-1,384,164);
        guide.Height=42;
        brokerGuide=Text("",17,green,true);
        Add(guide,brokerGuide,0);
        var legend=Text("같은 단계의 획득 비중   ·   50건 미만 등급 보류",15,grey);
        legend.ToolTip=GradeHelp.Replace("픽률","획득 비중");legend.HorizontalAlignment=HorizontalAlignment.Center;
        Add(guide,legend,1);
        brokerOrder=BrokerButton("",delegate{brokerSort=(brokerSort+1)%3;ShowBrokerList();});
        brokerOrder.Height=34;brokerOrder.Foreground=green;
        brokerOrder.ToolTip="목록을 코치 등급 → 승률 → 획득 비중 순으로 정렬해요. 아래 후보는 선택한 순서로 보여줘요.";
        Add(guide,brokerOrder,2);
        body.Children.Add(guide);
        brokerGrid=new WrapPanel{Height=264};
        body.Children.Add(brokerGrid);
        var compare=Row(-1,394,138);
        compare.Height=52;
        brokerCompare=Text("",18,B("F4F2E9"),true);
        brokerCompare.ToolTip="세 후보 중 실제 승률이 가장 높은 아이템을 추천해요. 승률이 같으면 획득 건수가 많은 쪽을 우선해요.\n"+
            "선택한 영웅의 획득 기록이 하나라도 50건 미만이면 세 후보 모두 같은 모드의 전체 영웅 통계로 비교해요.";
        Add(compare,brokerCompare,0);
        brokerUndo=BrokerButton("",delegate{brokerClaims[brokerTier]=0;ShowBrokerList();});
        brokerUndo.Foreground=gold;
        Add(compare,brokerUndo,1);
        brokerReset=BrokerButton("후보 초기화",delegate{brokerSelected.Clear();ShowBrokerList();});
        Add(compare,brokerReset,2);
        body.Children.Add(compare);
        brokerCards=new WrapPanel{Height=214};
        body.Children.Add(brokerCards);
        var footer=Row(-1,160);
        footer.Height=51;
        Add(footer,Text("영혼 0개  ·  전용 칸에 한 단계당 한 개만 받아요. 주력 능력치가 크게 줄어드는지 게임에서 확인하세요. 획득 기록은 이 경기의 알림만 멈춰요.",15,gold),0);
        Add(footer,BrokerButton("영웅 빌드 번호",OpenBuilds),1);
        body.Children.Add(footer);
        brokerHero.SelectionChanged+=delegate{if(BrowsingBroker)ShowBrokerList();};
        brokerQuery.TextChanged+=delegate{if(BrowsingBroker)ShowBrokerList();};
    }
    void OpenBroker(BuildHero who){
        brokerHero.SelectedIndex=who==null?0:builds.IndexOf(who)+1;
        int tier=Math.Min(4,Math.Max(1,(clock.Time(Now)+30)/BrokerInterval));
        Modal("BrokerPane","브로커 가이드   ·   겨울 한정");
        SelectBrokerTier(tier);
        RefreshStats(false);
    }
    void SelectBrokerTier(int tier){
        if(brokerTier!=tier)brokerSelected.Clear();
        brokerTier=tier;
        if(brokerQuery.Text.Length>0)brokerQuery.Clear();
        else ShowBrokerList();
    }
    void ToggleBrokerItem(BrokerItem item){
        if(item.Tier!=brokerTier)return;
        if(!brokerSelected.Remove(item)){
            if(brokerSelected.Count==3){
                brokerGuide.Text="후보가 세 개예요. 선택한 아이템을 다시 눌러 하나를 빼세요.";
                return;
            }
            brokerSelected.Add(item);
        }
        ShowBrokerList();
    }
    void ToggleBrokerClaim(BrokerItem item){
        brokerClaims[item.Tier]=brokerClaims[item.Tier]==item.Id?0:item.Id;
        ShowBrokerList();
    }
    void ResetBroker(){
        Array.Clear(brokerClaims,0,brokerClaims.Length);
        brokerSelected.Clear();
        if(BrowsingBroker)SelectBrokerTier(1);
    }
    double BrokerScore(BrokerItem i){var f=BrokerStat(i);return f==null?-1:f.Score;}
    static string BrokerNumbers(Figure f){
        return f==null?"획득 자료 없음":"승률 "+f.Rate+"   비중 "+f.Pick+"   ·   "+f.Count.ToString("N0")+"건";
    }
    void ShowBrokerList(){
        for(int t=1;t<=4;t++){
            var b=brokerStages[t];
            b.Content="T"+t+"    "+Stamp(t*BrokerInterval)+(BrokerClaimed(t)?"   ✓":"");
            b.Foreground=t==brokerTier?green:grey;
            b.Background=B(t==brokerTier?"20493F":"203438");
            b.BorderBrush=t==brokerTier?green:rule;
        }
        string key=BuildHero.Normalize(brokerQuery.Text);
        var stage=brokerItems.Where(i=>i.Tier==brokerTier).OrderByDescending(BrokerScore).ToList();
        brokerOrder.Content=new[]{"코치 등급 순 ↓","승률 순 ↓","획득 비중 순 ↓"}[brokerSort];
        var shown=stage.Where(i=>BuildHero.Normalize(i.Name+i.English+i.Kind+i.Role+i.Use).Contains(key)).ToList();
        if(brokerSort!=0)shown=shown.OrderByDescending(i=>{
            var f=BrokerStat(i);
            return f==null?-1:brokerSort==1?f.Win:f.Share;
        }).ToList();
        brokerGuide.Text=shown.Count==0?"검색 결과가 없어요. 입고 단계와 이름을 확인하세요.":
            "게임에 나온 세 아이템을 눌러 비교하세요.    "+brokerSelected.Count+" / 3     ·     다시 누르면 제외돼요.";
        brokerGrid.Children.Clear();
        foreach(var item in shown){
            var f=BrokerStat(item);
            bool on=brokerSelected.Contains(item);
            var lines=new StackPanel{Width=246};
            var title=Row(39,-1);
            Add(title,Text(f==null?"—":f.Grade,f==null||f.Score<0?14:18,GradeBrush(f),true),0);
            Add(title,Text(item.Name,item.Name.Length>12?14:16,on?green:B("EDF2EC"),true),1);
            lines.Children.Add(title);
            lines.Children.Add(Text(BrokerNumbers(f),14,on?green:grey));
            var b=new Button{Width=272,Height=60,Margin=new Thickness(3),Padding=new Thickness(2),Content=lines,Tag=item,
                BorderBrush=on?green:B("32494A"),Background=B(on?"245247":"203438"),
                ToolTip=item.English+"   ·   "+item.Kind+"   ·   "+item.Role+"   ·   "+item.Use+
                    "\n"+item.Effect+"\n"+item.Tip+(f==null?"":"\n"+f.Tooltip)};
            b.Click+=delegate{ToggleBrokerItem(item);};
            brokerGrid.Children.Add(b);
        }
        var claim=stage.FirstOrDefault(i=>i.Id==brokerClaims[brokerTier]);
        brokerUndo.Visibility=claim==null?Visibility.Collapsed:Visibility.Visible;
        brokerUndo.Content=claim==null?"":claim.Name+" 획득   ·   기록 취소";
        brokerReset.IsEnabled=brokerSelected.Count!=0;
        bool example=brokerSelected.Count==0;
        var cards=example?stage.Take(3).ToList():brokerSelected;
        var choice=cards.Count==3&&!example?BestBroker(cards.Select(i=>i.Id).ToArray(),BrokerHeroId):null;
        if(example)brokerCompare.Text="아이템 예시   ·   실제 후보는 게임에서 확인하세요";
        else if(choice==null)brokerCompare.Text="내 후보 "+cards.Count+"개   ·   세 개를 모두 고르면 승률이 가장 높은 아이템을 추천해요";
        else if(choice.Index<0)brokerCompare.Text="추천 보류   ·   "+StatsModeLabel+" 전체 영웅의 획득 기록이 없는 후보가 있어요";
        else{
            int best=choice.Index;
            string cohort=DraftWho(choice.Hero);
            if(choice.Hero!=BrokerHeroId)cohort+=" (영웅별 표본 부족)";
            brokerCompare.Text="추천   "+cards[best].Name+"   "+choice.Rates[best].Rate+"    ·    "+StatsModeLabel+" "+cohort;
        }
        brokerCards.Children.Clear();
        for(int i=0;i<cards.Count;i++)
            brokerCards.Children.Add(BrokerCard(cards[i],choice==null?BrokerStat(cards[i]):choice.Rates[i],choice!=null&&choice.Index==i));
    }
    Border BrokerCard(BrokerItem item,Figure f,bool first){
        var body=new StackPanel();
        var title=Row(-1,102);title.Height=30;
        Add(title,Text(item.Name,19,B("FAF5EA"),true),0);
        var grade=Text(first?"승률 1위":f==null?"—":f.Grade,17,first?green:GradeBrush(f),true);
        grade.HorizontalAlignment=HorizontalAlignment.Right;
        Add(title,grade,1);
        body.Children.Add(title);
        var numbers=Text(BrokerNumbers(f),16,green,true);
        numbers.Height=29;
        body.Children.Add(numbers);
        var effect=Text(item.Effect,16,B("E5EBE7"));
        // Keep Korean words together instead of leaving a couple of syllables on the last line.
        effect.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        if(effect.DesiredSize.Width>420){
            int cut=item.Effect.LastIndexOf(' ',item.Effect.Length*3/5);
            if(cut>0)effect.Text=item.Effect.Substring(0,cut)+"\n"+item.Effect.Substring(cut+1);
        }
        effect.TextWrapping=TextWrapping.Wrap;
        effect.Height=49;effect.LineHeight=22;
        body.Children.Add(effect);
        var tip=Text(item.Tip,15,gold);tip.Height=29;
        body.Children.Add(tip);
        var actions=Row(-1,132);actions.Height=45;
        Add(actions,Text(item.Kind+"   ·   "+item.Role+"   ·   "+item.Use,15,grey),0);
        var mark=BrokerButton(brokerClaims[item.Tier]==item.Id?"기록 취소":BrokerClaimed(item.Tier)?"획득 기록 변경":"획득 기록",()=>ToggleBrokerClaim(item));
        mark.Foreground=green;mark.Background=B("20443E");mark.ToolTip="게임에서 받은 아이템을 표시해요. 해당 단계의 알림을 멈춰요.";
        Add(actions,mark,1);body.Children.Add(actions);
        return new Border{Child=body,Tag=item,Width=457,Height=208,Margin=new Thickness(3),CornerRadius=new CornerRadius(11),
            BorderThickness=new Thickness(1),BorderBrush=first?green:B("344B49"),Background=B("101F22"),Padding=new Thickness(16,11,16,11)};
    }
 }
}
