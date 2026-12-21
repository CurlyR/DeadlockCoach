using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    enum ShopMode { Game, Queue, Manual }
    ShopMode shopMode=ShopMode.Game;
    bool? savedAuto;
    bool readingShop,readingSetting;
    int shopEpoch,manualPrice=800;
    double nextShop,nextSetting,seenItem=-100,confirmedItem=-100;
    PurchaseGoal pending,goal;
    ShopItem chosen;
    bool FollowQueue {get{return shopMode==ShopMode.Queue||shopMode==ShopMode.Game&&savedAuto!=false;}}
    bool Waiting {get{return FollowQueue&&goal==null;}}
    string GoalName {get{return goal!=null?goal.Item.Name:chosen!=null?chosen.Name:"";}}
    string ShopStatus {
        get {
            if(shopMode==ShopMode.Manual)return chosen==null?"직접 설정":"직접 선택";
            if(shopMode==ShopMode.Queue)return "빠른 구매 연동";
            return savedAuto==false?"자동 구매 꺼짐":savedAuto==true?"게임 설정 · 자동 구매":
                !clock.Game&&goal==null?"게임 설정":"설정 미확인 · 대기열 기준";
        }
    }
    void ShopLabels(){
        Txt("Cost").Text=Waiting?"—":goalCost.ToString("N0");
        Btn("Cheaper").IsEnabled=!Waiting&&goalCost>800;
        Btn("Dearer").IsEnabled=Waiting||goalCost<6400;
        string detail=Waiting?(!hudOn?"화면 인식 꺼짐":clock.Game?"첫 아이템 확인 중":"빠른 구매 대기"):
          GoalName==""?"금액 고정":GoalName+(goalCost==0?" · 이미 보유":goalCost<goal.Item.Price?" · 부품 반영":"");
        Txt("ItemIdea").Text=ShopStatus+"  /  "+detail;
        if(Get<StackPanel>("ShopPane").Visibility==Visibility.Visible){
            Txt("ShopState").Text=ShopStatus+"  ·  "+detail+(Waiting?"":"  ·  "+goalCost.ToString("N0")+" 영혼");
            if(QueueReview!="")Txt("ShopState").Text=QueueReview;
            Btn("FollowGame").Foreground=shopMode==ShopMode.Game?green:grey;
            Btn("FollowQueue").Foreground=shopMode==ShopMode.Queue?green:grey;
            Btn("FollowManual").Foreground=shopMode==ShopMode.Manual?green:grey;
        }
    }
    void ClearShop(){
        ForgetLinked();
        shopEpoch++;nextShop=0;seenItem=confirmedItem=-100;pending=null;
        goal=chosen==null?null:new PurchaseGoal(chosen,new HashSet<string>());
        goalCost=goal!=null?goal.Price:manualPrice;
        if(Blocking)RefreshPlanButtons();
    }
    void ChooseShop(ShopMode mode,ShopItem selected=null){
        lastQueue="";lastQueueAt=-100;
        shopMode=mode;chosen=selected;
        if(selected!=null)planNext.Remove(selected);
        ClearShop();PaintHud(clock.Time(Now));
    }
    void AcceptShop(PurchaseGoal data,int epoch,double stamp){
        if(epoch!=shopEpoch||!hudOn)return;
        if(FollowQueue&&goal!=null&&data!=null&&!data.Same(goal)){
            lastQueue="";lastQueueAt=-100;
            ForgetLinked();
            goal=null;goalCost=manualPrice;
            if(Blocking)RefreshPlanButtons();
            PaintHud(clock.Time(Now));
        }
        if(data==null||stamp-seenItem>1.6||!data.Same(pending)){
            pending=data;
            if(data!=null)seenItem=stamp;
            return;
        }
        // Follow the confirmed head only. A single flickering component icon
        // must not discount subsequent purchases in the local plan.
        var owned=new HashSet<string>(data.Owned);
        owned.IntersectWith(pending.Owned);
        var prior=pending;
        pending=data;
        var stable=new PurchaseGoal(data.Item,owned);
        if(stable.Price!=data.Price)return;
        seenItem=confirmedItem=stamp;
        bool changed=MatchPlan(data,prior,stamp);
        if(changed||!stable.Same(goal)||!owned.SetEquals(goal.Owned)){
            goal=stable;planNext.Remove(goal.Item);
            goalCost=PlanHeadCost;
            if(Blocking)RefreshPlanButtons();
            PaintHud(clock.Time(Now));
        }
    }
    void ExpireShop(double now){
        if(linkedPlan&&(!CanLink||now-linkedAt>2.1)){
            ForgetLinked();
            if(Blocking)RefreshPlanButtons();
        }
        if(goal!=null&&now-confirmedItem>2.1&&(chosen==null||goal.Owned.Count>0))ClearShop();
    }
    void PollShop(double now){
        if(shopMode==ShopMode.Game&&!readingSetting&&now>=nextSetting){
            nextSetting=now+8;readingSetting=true;
            ThreadPool.QueueUserWorkItem(delegate{
                var value=QuickSetting.Read();
                if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                    readingSetting=false;
                    if(savedAuto==value)return;
                    savedAuto=value;
                    if(shopMode==ShopMode.Game)ClearShop();
                }));
            });
        }
        if(!hudOn||(!FollowQueue&&chosen==null))return;
        ExpireShop(now);
        if(readingShop||now<nextShop)return;
        int gen=shopEpoch;var selected=chosen;bool planning=planNext.Count>0;
        bool preview=CanLink;
        nextShop=now+.49;readingShop=true;
        ThreadPool.QueueUserWorkItem(delegate{
            var result=GameClock.Purchase(selected,planning,preview);
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                readingShop=false;
                if(Now-now<1.3)AcceptShop(result,gen,now);
            }));
        });
    }
    void Choices(){
        var list=Get<StackPanel>("Choices");list.Children.Clear();
        planAdd.Clear();
        string q=Get<TextBox>("ShopQuery").Text.Trim().Replace(" ","").ToLowerInvariant();
        foreach(var entry in ShopBook.All.Where(x=>(x.Name+x.English+x.Category+x.Price).Replace(" ","").ToLowerInvariant().Contains(q))){
            var item=entry;
            var row=Row(250,128,133);
            Add(row,Text(item.Name,16,white,true),0);
            Add(row,Text(item.Category,15,grey),1);
            var price=Text(item.Price.ToString("N0")+" 영혼",15,gold);
            price.HorizontalAlignment=HorizontalAlignment.Right;Add(row,price,2);
            var b=new Button{Content=row,Height=43,ToolTip=item.English+" · 첫 목표로 선택"};
            b.Click+=delegate{ChooseShop(ShopMode.Manual,item);ClosePanel();};
            var choice=Row(-1,100);
            Add(choice,b,0);Add(choice,PlanAddButton(item),1);
            list.Children.Add(choice);
        }
        if(list.Children.Count==0)list.Children.Add(Text("이름이나 가격을 다시 확인하세요.",15,grey));
        Get<ScrollViewer>("ShopScroll").ScrollToHome();
    }
    void InitShop(){
        Bind("ShopGoal",()=>{
            Modal("ShopPane","구매 목표");
            ShopLabels();PaintPlan();Choices();Get<TextBox>("ShopQuery").Focus();
        });
        Bind("FollowGame",()=>{ChooseShop(ShopMode.Game);nextSetting=0;ClosePanel();});
        Bind("FollowQueue",()=>{ChooseShop(ShopMode.Queue);ClosePanel();});
        Bind("FollowManual",()=>{ChooseShop(ShopMode.Manual);Get<TextBox>("ShopQuery").Focus();});
        Get<TextBox>("ShopQuery").TextChanged+=delegate{Choices();};
    }
 }
}
