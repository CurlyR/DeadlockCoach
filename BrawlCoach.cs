using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 // Each row holds cumulative ranks, not a claimed record of points spent.
 sealed class BrawlPlan {
    public readonly int Id;
    public readonly int[] Order;
    public readonly string Reason;
    public readonly string[] Ranks;
    static readonly int[] cost={0,1,3,8},budget={6,12,17,22,32};
    public BrawlPlan(string row){
        var p=row.Split('\t');
        if(p.Length!=5||!int.TryParse(p[0],out Id)||new string(p[1].OrderBy(c=>c).ToArray())!="1234"||
           String.IsNullOrWhiteSpace(p[2]))throw new InvalidDataException("brawl-skills.tsv");
        Order=p[1].Select(c=>c-'1').ToArray();Reason=p[2];Ranks=p[3].Split('/');
        if(Ranks.Length!=5)throw new InvalidDataException("round count");
        for(int r=0;r<5;r++){
            string ranks=Ranks[r],previous=r==0?"0000":Ranks[r-1];
            if(ranks.Length!=4||ranks.Where((c,i)=>c<previous[i]||c>'3').Any()||
                ranks.Sum(c=>cost[c-'0'])!=budget[r])throw new InvalidDataException("invalid skill cost "+Id);
        }
    }
    public static int Points(int round){return budget[round-1]-(round==1?0:budget[round-2]);}
    public string[] Steps(int round,HeroLesson lesson,bool shortForm){
        var ranks=Ranks[round-1];var prior=round==1?"0000":Ranks[round-2];
        return Order.Where(i=>ranks[i]>prior[i]).Select(i=>(i+1)+"번"+
            (shortForm?"":" "+lesson.Names[i])+" "+ranks[i]+"단계").ToArray();
    }
 }
 partial class Coach {
    readonly Dictionary<int,BrawlPlan> brawlPlans=new Dictionary<int,BrawlPlan>();
    int observedRound,manualRound,roundVote;
    double roundAt=-100,skillsUntil=-100;
    TextBlock skillHero,skillTitle,skillDetail,skillRound;
    Button[] roundTabs=new Button[6];
    int SelectedRound{get{return manualRound>0?manualRound:observedRound;}}
    int PlannedRound{get{return Math.Max(1,SelectedRound);}}
    string RoundLabel{get{return SelectedRound==0?"1R 예시":SelectedRound+"R"+(manualRound>0?" 직접":"");}}
    void ShowSkillReminder(double duration){
        skillsUntil=Math.Max(skillsUntil,Now+duration);draftOverlayKey="";
    }
    void ResetBrawlPlan(){
        observedRound=manualRound=roundVote=0;roundAt=skillsUntil=-100;
        draftOverlayKey="";
    }
    void SetRound(int chosen){
        manualRound=chosen;roundVote=0;
        ShowSkillReminder(24);PaintDraft();
    }
    void ReadRound(int value,double at){
        if(value<1||value>5||value<=observedRound){roundVote=0;return;}
        if(roundVote!=value||at<=roundAt||at-roundAt>4){
            roundVote=value;roundAt=at;nextMode=at+.52;return;
        }
        if(at-roundAt<.24)return;
        roundVote=0;
        bool changed=observedRound>0;
        observedRound=value;
        if(value>manualRound)manualRound=0;
        if(changed&&draftHeld&&!draftEditing)ApplyDraft(null);
        ShowSkillReminder(24);
        if(BrowsingDraft)PaintDraft();
    }
    void RetryHero(){
        ForgetHero();draftHero.SelectedIndex=0;
        RefreshHeroBadge(Now);PaintDraft();
    }
    void InitBrawlPlan(StackPanel pane){
        foreach(string line in ResourceText("brawl-skills.tsv").Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries)){
            var p=new BrawlPlan(line);brawlPlans.Add(p.Id,p);
        }
        if(brawlPlans.Count!=lessons.Count||lessons.Keys.Any(k=>!brawlPlans.ContainsKey(k)))
            throw new InvalidDataException("Incomplete brawl roster");
        var body=Row(223,-1,289,124);
        var left=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        skillHero=Text("",19,green,true);left.Children.Add(skillHero);
        skillRound=Text("",15,grey);skillRound.Margin=new Thickness(0,5,0,0);left.Children.Add(skillRound);
        Add(body,left,0);
        var middle=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
        skillTitle=Text("",20,white,true);
        skillTitle.Height=29;middle.Children.Add(skillTitle);
        skillDetail=Text("",15,grey);skillDetail.Margin=new Thickness(0,5,0,0);
        skillDetail.TextTrimming=TextTrimming.CharacterEllipsis;middle.Children.Add(skillDetail);Add(body,middle,1);
        var controls=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var caption=Text("라운드 선택",14,grey,true);caption.Margin=new Thickness(4,0,0,4);controls.Children.Add(caption);
        var numbers=new StackPanel{Orientation=Orientation.Horizontal};
        for(int i=0;i<=5;i++){
            int index=i;
            var b=roundTabs[i]=CounterButton(i==0?"자동":i.ToString(),()=>SetRound(index));
            b.Width=i==0?54:36;b.Height=32;
            b.ToolTip=i==0?"게임 화면에서 라운드를 다시 확인해요.":i+"라운드의 추천 배분을 봅니다. 더 높은 라운드를 확인하면 자동으로 넘어가요.";
            numbers.Children.Add(b);
        }
        controls.Children.Add(numbers);Add(body,controls,2);
        var retry=CounterButton("영웅 재인식",RetryHero);retry.Height=40;
        retry.ToolTip="잘못 인식했다면 내 영웅으로 부활한 후 누르세요. 새로 확인할 때까지 이전 영웅을 지웁니다.";
        Add(body,retry,3);
        pane.Children.Add(new Border{Background=B("102023"),CornerRadius=new CornerRadius(10),Padding=new Thickness(16,8,10,8),
            Margin=new Thickness(3,1,3,4),Height=86,Child=body});
    }
    string CurrentUpgrades(int id,bool compact){
        if(id==0)return "내 영웅을 선택하면 스킬 순서가 표시돼요";
        var steps=brawlPlans[id].Steps(PlannedRound,lessons[id],compact);
        if(steps.Length==4)return steps[0]+"  →  나머지 세 스킬 각 1단계";
        return String.Join("  →  ",steps);
    }
    void PaintSkills(int hero){
        int r=PlannedRound;
        for(int i=0;i<=5;i++)CounterSelected(roundTabs[i],i==manualRound);
        skillHero.Text=hero==0?"스킬 강화":DraftWho(hero)+" · 스킬 강화";
        skillRound.Text=RoundLabel+"   ·   "+BrawlPlan.Points(r)+"점"+(hero==0?"":BrawlSelection==0?"   ·   영웅 고정":"   ·   내 선택");
        skillTitle.Text=CurrentUpgrades(hero,false);
        skillTitle.FontSize=skillTitle.Text.Length>38?16:20;
        if(hero==0){
            skillDetail.Text=BrawlSelection>builds.Count?"전체 영웅 기준으로 아이템을 비교합니다.":
                !hudOn||!autoHero?"영웅 인식이 꺼져 있어요. 위의 내 영웅에서 직접 선택하세요.":
                "하단 스킬을 확인하고 있어요. 선택 화면에서는 위의 내 영웅을 직접 지정할 수도 있어요.";
        }else{
            var plan=brawlPlans[hero];
            string levels=String.Join(" · ",plan.Ranks[r-1].Select((c,i)=>(i+1)+"번 "+c));
            skillDetail.Text="누적 목표   "+levels+"     /     "+(r==1?plan.Reason:"이미 올린 단계는 건너뛰세요.");
        }
        skillTitle.ToolTip=skillDetail.ToolTip=hero==0?skillDetail.Text:
            String.Join("\n",Enumerable.Range(1,5).Select(k=>k+"R   "+String.Join(" → ",brawlPlans[hero].Steps(k,lessons[hero],false))))+
            "\n각 라운드의 추천 목표예요. 실제로 쓴 포인트는 확인하지 않아요.";
    }
    string SkillSummary(int hero){
        if(hero==0)return "내 영웅 선택 후 강화 순서 확인";
        string text=CurrentUpgrades(hero,false);
        return RoundLabel+"  "+(text.Length<=33?text:CurrentUpgrades(hero,true));
    }
    FrameworkElement SkillLayer(int hero){
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        body.Children.Add(Text(DraftWho(hero)+"   ·   "+RoundLabel+"   ·   강화 목표 "+BrawlPlan.Points(PlannedRound)+"점",16,green,true));
        var rows=brawlPlans[hero].Steps(PlannedRound,lessons[hero],false);
        for(int i=0;i<rows.Length;i+=2){
            var label=Text(String.Join("   →   ",rows.Skip(i).Take(2)),18,white,true);
            body.Children.Add(new Viewbox{Height=26,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Child=label});
        }
        return new Border{Background=B("F3102023"),BorderBrush=B("47796D"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(9),Padding=new Thickness(13,7,13,7),Child=body};
    }
    void DisplaySkills(System.Drawing.Rectangle client){
        int hero=DraftHeroId;
        string key="skills/"+hero+"/"+RoundLabel;
        int count=brawlPlans[hero].Steps(PlannedRound,lessons[hero],true).Length;
        ShowDraftLayer(client,key,445,count>2?95:69,()=>SkillLayer(hero),true);
    }
 }
}
