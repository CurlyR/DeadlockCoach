using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    // Never overwrite a plan that the user has edited. Two matching reads
    // confirm optional trailing icons. Drop them when the head expires.
    readonly List<ShopItem> planNext=new List<ShopItem>(2);
    bool linkedPlan;
    double linkedAt=-100;
    string lastQueue="";
    double lastQueueAt=-100;
    string QueueReview {get{
        return Waiting&&autoPlan&&hudOn&&!foreground&&planNext.Count==0&&Now-lastQueueAt<20&&lastQueue!=""?
            "직전 연동 · "+lastQueue:"";
    }}
    bool CanLink{get{return FollowQueue&&autoPlan&&(planNext.Count==0||linkedPlan);}}
    bool ForgetLinked(){
        if(!linkedPlan)return false;
        linkedPlan=false;linkedAt=-100;planNext.Clear();
        goalCost=PlanHeadCost;
        return true;
    }
    bool MatchPlan(PurchaseGoal now,PurchaseGoal prior,double stamp){
        if(!CanLink)return ForgetLinked();
        if(now.Following.Length!=prior.Following.Length)return false;
        for(int i=0;i<now.Following.Length;i++)if(now.Following[i]!=prior.Following[i])return false;
        if(now.Following.Length==0){lastQueue="";return ForgetLinked();}
        linkedAt=lastQueueAt=stamp;
        if(linkedPlan&&planNext.Count==now.Following.Length&&planNext[0]==now.Following[0]&&
            (planNext.Count==1||planNext[1]==now.Following[1]))return false;
        planNext.Clear();planNext.AddRange(now.Following);linkedPlan=true;
        lastQueue=now.Item.Name;
        foreach(var item in planNext)lastQueue+=" → "+item.Name;
        return true;
    }
    readonly Dictionary<ShopItem,Button> planAdd=new Dictionary<ShopItem,Button>();
    readonly TextBlock[] planNames=new TextBlock[3],planPrices=new TextBlock[3],
                         planTotals=new TextBlock[3],planNeeds=new TextBlock[3];
    readonly Button[] planActions=new Button[3];
    Button planClear;
    string PlanHint {get;set;}
    int PlanHeadCost {
        get{return goal==null?manualPrice:planNext.Count>0&&goal.Owned.Contains(goal.Item.Id)?0:goal.Price;}
    }
    static int[] PlanCosts(PurchaseGoal first,int headCost,List<ShopItem> next){
        var costs=new int[next.Count+1];
        costs[0]=headCost;
        var bag=first==null?new HashSet<string>():new HashSet<string>(first.Owned);
        if(first!=null&&bag.Add(first.Item.Id))first.Item.ConsumeParts(bag);
        for(int i=0;i<next.Count;i++){
            var item=next[i];
            if(bag.Contains(item.Id))continue;
            costs[i+1]=item.Price-item.ConsumeParts(bag);
            bag.Add(item.Id);
        }
        return costs;
    }
    void ResetPlan(){
        linkedPlan=false;linkedAt=lastQueueAt=-100;lastQueue="";
        planNext.Clear();
        PlanHint="";
        goalCost=PlanHeadCost;
    }
    void EditPlan(ShopItem add,int remove=-1){
        if(add!=null){
            if(planNext.Count>=2||planNext.Contains(add)||goal!=null&&goal.Item==add)return;
            planNext.Add(add);
        }else if(remove>=0){
            if(remove>=planNext.Count)return;
            planNext.RemoveAt(remove);
        }else ResetPlan();
        linkedPlan=false;linkedAt=lastQueueAt=-100;lastQueue="";goalCost=PlanHeadCost;
        PaintHud(clock.Time(Now));
        RefreshPlanButtons();
        Get<TextBox>("ShopQuery").SelectAll();
        Get<TextBox>("ShopQuery").Focus();
    }
    static Button PlanButton(string label,string hint,Action click){
        var b=new Button{Content=label,Height=27,Padding=new Thickness(5,1,5,1),
            Margin=new Thickness(4,0,0,0),Foreground=green,Background=rule,
            FontSize=14,ToolTip=hint};
        b.Click+=delegate{click();};
        return b;
    }
    void ShowAdd(ShopItem item,Button b){
        bool present=planNext.Contains(item)||goal!=null&&goal.Item==item;
        b.IsEnabled=!present&&planNext.Count<2;
        b.Content=present?"선택됨":planNext.Count>=2?"가득 참":"＋ 다음";
    }
    void RefreshPlanButtons(){
        foreach(var entry in planAdd)ShowAdd(entry.Key,entry.Value);
    }
    Button PlanAddButton(ShopItem item){
        var b=PlanButton("","첫 목표를 유지하고 다음 순서에 추가",()=>EditPlan(item));
        b.Height=33;
        planAdd.Add(item,b);ShowAdd(item,b);
        return b;
    }
    static Grid PlanRow(){var row=Row(-1,98,118,128,90);row.Height=31;return row;}
    void InitPlan(){
        var panel=Get<StackPanel>("PlanPanel");
        var header=PlanRow();
        string[] labels={"구매 순서  ·  최대 3개","추가 비용","누적 영혼","현재 부족액"};
        for(int i=0;i<4;i++)Add(header,Text(labels[i],14,grey,true),i);
        planClear=PlanButton("비우기","첫 목표를 유지하고 다음 목표만 비우기",()=>EditPlan(null));
        Add(header,planClear,4);panel.Children.Add(header);
        for(int i=0;i<3;i++){
            var row=PlanRow();
            Add(row,planNames[i]=Text("",15,white,true),0);
            planNames[i].TextTrimming=TextTrimming.CharacterEllipsis;
            Add(row,planPrices[i]=Text("",15,grey),1);
            Add(row,planTotals[i]=Text("",15,white,true),2);
            Add(row,planNeeds[i]=Text("",15,gold),3);
            int index=i-1;
            planActions[i]=i==0?PlanButton("다음으로","2번을 직접 선택한 첫 목표로 변경해요. 게임에서 구매하지 않아요.",()=>{
                if(planNext.Count>0){
                    linkedPlan=false;
                    ChooseShop(ShopMode.Manual,planNext[0]);
                }
            }):PlanButton("삭제","이 목표를 계획에서 삭제",()=>EditPlan(null,index));
            Add(row,planActions[i],4);
            panel.Children.Add(row);
        }
        PlanHint="";
    }
    static string PlanNeed(int total,int cash){
        return cash<0?"잔액 대기":cash>=total?"충분":(total-cash).ToString("N0")+" 부족";
    }
    void PaintPlan(){
        int count=planNext.Count+1;
        bool open=Blocking&&Get<StackPanel>("ShopPane").Visibility==Visibility.Visible;
        PlanHint="";
        if(!open&&count==1&&saleCredit==0)return;
        var costs=PlanCosts(goal,goalCost,planNext);
        int total=0,cash=HasCash?balance:-1;
        string summary=(GoalName==""?"첫 목표":GoalName)+" "+(Waiting?"대기":goalCost==0?"보유 중":PlanNeed(goalCost,cash));
        for(int i=0;i<3;i++){
            bool filled=i<count;
            if(filled)total+=costs[i];
            if(i>0&&filled&&!Waiting)summary+="  ·  "+(i+1)+"개 누적 "+total.ToString("N0");
            if(!open)continue;
            string name=i==0?(Waiting?"첫 목표 대기":goal==null?"고정 금액":goal.Item.Name):
                filled?planNext[i-1].Name:"‘＋ 다음’으로 추가";
            planNames[i].Text=(i+1)+"   "+(i>0&&filled&&linkedPlan?"자동 · ":"")+name;
            planNames[i].Foreground=filled?white:grey;
            bool priced=filled&&!Waiting;
            planPrices[i].Text=!priced?"—":costs[i]==0?"보유":costs[i].ToString("N0");
            planTotals[i].Text=priced?total.ToString("N0"):"—";
            planNeeds[i].Text=priced?PlanNeed(total,cash):"—";
            planNeeds[i].Foreground=!priced||cash<0?grey:cash>=total?green:gold;
            planActions[i].IsEnabled=i==0?count>1:filled;
        }
        if(open)planClear.IsEnabled=count>1;
        PaintSale(total,cash,open);
        if(count==1)return;
        if(saleCredit==0||Waiting)PlanHint=(linkedPlan?"자동 ":"")+count+"개 "+(Waiting?"· 첫 목표 대기":total.ToString("N0")+" · "+PlanNeed(total,cash));
        Txt("Buy").Text=Waiting?"빠른 구매 첫 목표를 확인하면 다음 목표의 누적액을 계산해요.":summary;
    }
 }
}
