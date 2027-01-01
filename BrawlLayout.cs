using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    static Viewbox BrawlLine(string value,int size,Brush tint){
        return new Viewbox{Height=size+7,StretchDirection=StretchDirection.DownOnly,
            HorizontalAlignment=HorizontalAlignment.Left,Child=Text(value,size,tint,true)};
    }
    string BrawlUpgradeText(int hero,bool compact){
        if(hero==0)return BrawlSelection>builds.Count||!autoHero||!hudOn?
            "코치에서 내 영웅을 선택하세요":"내 영웅 확인 중";
        var full=CurrentUpgrades(hero,false);
        return compact||full.Length>34?CurrentUpgrades(hero,true):full;
    }
    bool CheckingOffers{get{return draftEditing&&reviewManual||pendingDraft!=null&&liveDraft==null&&
        (!draftEditing||!SameDraft(sourceDraft,pendingDraft));}}
    string ItemPrompt(){
        if(CheckingOffers)return "새 후보 확인 중";
        if(draftEditing)return "비교할 후보를 더 골라 주세요";
        if(!hudOn)return "화면 인식 꺼짐 · 코치에서 직접 비교";
        return "선택 화면 대기";
    }
    // Live choices always come from two matching reads. A manual comparison
    // can be shown separately but must not inherit the wheel's positions.
    DraftRead ManualComparison(){
        return CheckingOffers||!draftEditing||draftHeld||draftChoices.Count<2?null:
            new DraftRead{Ids=draftChoices.ToArray(),Enhanced=draftChoices.Select(draftUp.Contains).ToArray(),
                Bonuses=draftChoices.Select(id=>Bundle(sourceDraft,id)).ToArray()};
    }
    string UnconfirmedNames(DraftRead read){
        return String.Join("  ·  ",read.Ids.Select(id=>id==0?"?":draftItems[id].Name));
    }
    string ChoiceText(DraftRead read,int hero,bool manual){
        if(read==null)return ItemPrompt();
        if(read.Covered>=0)return UnconfirmedNames(read);
        var pick=PickDraft(read.Ids,id=>read.Enhanced[Array.IndexOf(read.Ids,id)],hero,read);
        if(pick.Id==0)return ItemPrompt();
        return PickLine(pick,read.Ids,!manual&&read.Arc);
    }
    FrameworkElement BrawlStrip(int hero,DraftRead read,bool manual,bool small=false){
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        string title=(hero==0?"길거리 난투":DraftWho(hero))+"   ·   "+RoundLabel;
        if(!small){
            var head=Row(-1,130);head.Height=28;
            Add(head,BrawlLine(title,16,white),0);
            var points=Text(hero==0?"강화 순서 대기":"이번 라운드  "+BrawlPlan.Points(PlannedRound)+"점",14,grey);
            points.HorizontalAlignment=HorizontalAlignment.Right;
            Add(head,points,1);body.Children.Add(head);
        }
        var skill=Row(small?96:88,-1);skill.Height=29;
        Add(skill,BrawlLine(small?RoundLabel+" 스킬":"스킬 강화",15,green),0);
        Add(skill,BrawlLine(BrawlUpgradeText(hero,small),17,white),1);
        body.Children.Add(skill);
        var item=Row(small?96:88,-1);item.Height=29;
        string label=manual?"직접 비교":read==null?"아이템":"아이템 추천";
        if(read!=null&&read.Covered>=0)
            label=DraftPosition(read.Covered,true)+(read.RetryTitle?" 확인 중":" 가림");
        Add(item,BrawlLine(label,15,gold),0);
        Add(item,BrawlLine(ChoiceText(read,hero,manual),17,read==null?grey:gold),1);
        body.Children.Add(item);
        return new Border{Width=460,Height=small?72:105,Background=B("F3102023"),BorderBrush=B("47796D"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Padding=new Thickness(14,5,14,5),Child=body};
    }
    bool BrawlStripAllowed{
        get{return BrawlInPlay&&hudOn&&!tabHeld;}
    }
    bool BrawlPreparing(double now){
        // The wheel moves the countdown caption down and may cover it.
        // A fresh selection screen is itself evidence of preparation.
        return BrawlStripAllowed&&(now<countdownUntil||
            ((liveDraft!=null||coveredDraft!=null)&&now-lastDraftResponse<=1.8));
    }
    void DisplayBrawlStrip(D.Rectangle client,double now){
        int hero=DraftHeroId;
        // Keep the strip clear of a tooltip even during the first vote.
        bool hover=pendingDraft!=null&&pendingDraft.Arc&&HoveringWheel(client);
        bool small=hover||now>=skillsUntil&&GetAsyncKeyState(0x12)>=0;
        var manual=ManualComparison();
        string key="strip/"+hero+"/"+RoundLabel+"/"+small+"/"+draftEditing+"/"+ItemPrompt()+"/"+
            BrawlSelection+"/"+autoHero+"/"+hudOn+"/"+counterFocus+"/"+skillView+"/"+priorityEnemy+"/"+String.Join(",",counterEnemies)+"/"+
            (manual==null?"":manual.RewardKey());
        ShowDraftLayer(client,key,460,small?72:105,()=>BrawlStrip(hero,manual,draftEditing&&!CheckingOffers,small),
            true,dock:hover?DraftHoverBounds(client):(Rect?)null);
    }
    FrameworkElement ChoiceHeader(DraftRead read,PickAdvice advice,int hero){
        var columns=Row(308,12,-1);columns.Width=read.Ids.Length*320-8;columns.Height=50;
        var item=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,8,0)};
        string label=advice.Reason,choice=PickLine(advice,read.Ids,read.Arc);
        if(read.Covered>=0){
            label=DraftPosition(read.Covered,true)+(read.RetryTitle?" 후보 확인 중":" 가림 · 커서를 옮겨 주세요");
            choice=UnconfirmedNames(read);
        }
        item.Children.Add(BrawlLine((read.Broker?"브로커 선택":"아이템 선택")+"   ·   "+label,13,gold));
        item.Children.Add(BrawlLine(choice,read.Covered>=0?17:20,white));
        Add(columns,item,0);
        Add(columns,new Border{Width=1,Margin=new Thickness(0,8,0,8),Background=rule},1);
        var skills=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,12,0)};
        skills.Children.Add(BrawlLine("스킬 강화   ·   "+(hero==0?"영웅 미확인":DraftWho(hero))+"   ·   "+RoundLabel+
            (hero==0?"":"   ·   "+BrawlPlan.Points(PlannedRound)+"점"),13,green));
        skills.Children.Add(BrawlLine(BrawlUpgradeText(hero,false),19,white));
        Add(columns,skills,2);
        return new Border{Height=50,Background=B("FA102024"),CornerRadius=new CornerRadius(7),
            Margin=new Thickness(4,0,4,0),Child=columns};
    }
 }
}
