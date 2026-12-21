using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    void CheckPlan(){
        var mode=shopMode;var initial=chosen;
        var baseItem=ShopBook.ById["380806748"];
        var mid=ShopBook.ById["3261353684"];
        var final=ShopBook.ById["915014646"];
        var other=ShopBook.ById["84321454"];
        var shield=ShopBook.ById["112198670"];
        var armor=ShopBook.ById["805079544"];
        var bag=new HashSet<string>{"1672893796"};
        var shared=new PurchaseGoal(shield,bag);
        Assert(PlanCosts(shared,shared.Price,new List<ShopItem>{armor}).SequenceEqual(new[]{800,1600}),
            "one inventory component cannot discount two upgrades");
        Assert(shared.Owned.SetEquals(bag),"pricing does not mutate inventory");
        var partial=new PurchaseGoal(mid,new HashSet<string>{baseItem.Id});
        Assert(PlanCosts(partial,partial.Price,new List<ShopItem>{final}).SequenceEqual(new[]{1600,3200}),
            "purchased intermediate replaces its component");
        var two=new PurchaseGoal(ShopBook.ById["2152872419"],new HashSet<string>{"3331811235","3077079169"});
        Assert(PlanCosts(two,two.Price,new List<ShopItem>{ShopBook.ById["690458959"]}).SequenceEqual(new[]{800,3200}),
            "all ingredients consumed exactly once");

        ResetPlan();ChooseShop(ShopMode.Manual,baseItem);
        manualCash=true;balance=1900;
        Btn("ShopGoal").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Get<TextBox>("ShopQuery").Text="쿨다운";
        Assert(!planAdd[baseItem].IsEnabled&&planAdd[mid].IsEnabled,"catalog goal and next buttons");
        planAdd[mid].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        planAdd[final].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        EditPlan(other);EditPlan(mid);
        Assert(planNext.Count==2&&planNext[1]==final&&goal.Item==baseItem,"capacity and first goal");
        Assert(planTotals[1].Text==3200.ToString("N0")&&planTotals[2].Text==6400.ToString("N0")
            &&planNeeds[2].Text.Contains(4500.ToString("N0"))&&PlanHint.Contains(4500.ToString("N0")),
            "cumulative costs and remaining across three upgrades");
        Shot("shop-plan");
        Assert(Get<StackPanel>("PlanPanel").ActualHeight<=132,"compact plan");
        manualCash=false;InvalidateWallet();PaintHud(clock.Time(Now));
        Assert(planNeeds[2].Text=="잔액 대기"&&!PlanHint.Contains(4500.ToString("N0")),"cash expires");
        planActions[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(chosen==mid&&planNext.Count==1&&planNext[0]==final,"advance without sending input");
        planActions[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(PlanHint==""&&chosen==mid,"remove following goal restores single mode");
        EditPlan(final);planClear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(planNext.Count==0&&goalCost==mid.Price,"clear leaves the first goal");
        Get<TextBox>("ShopQuery").Text="";ClosePanel();

        ChooseShop(ShopMode.Queue);EditPlan(mid);EditPlan(final);
        var q=new PurchaseGoal(baseItem,new HashSet<string>());
        AcceptShop(q,shopEpoch,Now);Assert(Waiting&&PlanHint.Contains("대기"),"no prices on unconfirmed head");
        AcceptShop(q,shopEpoch,Now);Assert(!Waiting&&PlanHint.Contains(6400.ToString("N0")),"queue linked");
        AcceptShop(partial,shopEpoch,Now);
        Assert(Waiting&&planNext.Count==2&&PlanHint.Contains("대기"),"single frame does not advance");
        AcceptShop(partial,shopEpoch,Now);
        Assert(planNext.Count==1&&planNext[0]==final&&goalCost==1600&&PlanHint.Contains(4800.ToString("N0")),
            "confirmed new queue head is not charged twice");
        ExpireShop(Now+3);PaintHud(clock.Time(Now));
        Assert(Waiting&&planNext.Count==1&&PlanHint.Contains("대기"),"lost head keeps manual choices");

        ResetPlan();ChooseShop(ShopMode.Manual,other);EditPlan(shield);EditPlan(armor);
        var inventory=new PurchaseGoal(other,bag);
        AcceptShop(inventory,shopEpoch,Now);
        Assert(PlanHint.Contains(4800.ToString("N0")),"one frame cannot discount following goals");
        AcceptShop(inventory,shopEpoch,Now);
        Assert(PlanHint.Contains(4000.ToString("N0")),"stable inventory discounts later goals");
        var already=new PurchaseGoal(other,new HashSet<string>{other.Id,shield.Id});
        AcceptShop(already,shopEpoch,Now);AcceptShop(already,shopEpoch,Now);
        Assert(goalCost==0&&PlanHint.Contains(1600.ToString("N0")),"already owned entries cost nothing");
        ExpireShop(Now+3);PaintHud(clock.Time(Now));
        Assert(goalCost==1600&&PlanHint.Contains(4800.ToString("N0")),"stale inventory removed even for a plain head");
        ChooseShop(ShopMode.Manual);
        Assert(PlanHint.Contains((manualPrice+3200).ToString("N0")),"fixed amount leaves following costs intact");
        Reset();Assert(planNext.Count==0&&PlanHint=="","new match clears following goals");
        ChooseShop(mode,initial);
        Console.WriteLine("Shop plan controls, cumulative costs, inventory and queue continuity passed");
    }
 }
}
