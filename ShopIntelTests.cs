using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    // Synthetic contrast cells exercise the matcher without embedding icons.
    void ShapeFixture(D.Bitmap image,ShopItem item,int x,int y,int size){
        int i=0;
        for(int row=0;row<12;row++)for(int col=0;col<12&&col-row<=6;col++){
            int n=(int)Math.Max(0,Math.Min(255,126+item.Features[i++]*530));
            int a=x-size/2+(int)Math.Round(col*size/12.0);
            int b=y-size/2+(int)Math.Round(row*size/12.0);
            for(int u=a;u<x-size/2+(int)Math.Round((col+1)*size/12.0);u++)
            for(int v=b;v<y-size/2+(int)Math.Round((row+1)*size/12.0);v++)
                image.SetPixel(u,v,D.Color.FromArgb(n,n,n));
        }
    }
    void CheckShopIntel(){
        var previousMode=shopMode;var prevSelected=chosen;
        int oldFilter=purchaseFilter;bool oldLink=autoPlan,oldFocus=foreground;
        foreground=false;
        Reset();autoPlan=true;purchaseFilter=0;
        var first=ShopBook.ById["380806748"];var mid=ShopBook.ById["3261353684"];
        var last=ShopBook.ById["915014646"];var alt=ShopBook.ById["690458959"];
        PurchaseGoal full=null;
        foreach(int offset in new[]{0,50}){
            using(var strip=new D.Bitmap(736,146)){
                ShapeFixture(strip,first,495+offset,91,54);
                ShapeFixture(strip,last,643+offset,91,54);
                var gap=new QuickBuy(strip,1080).Read(null,false,true);
                Assert(gap!=null&&gap.Item==first&&gap.Following.Length==0,"do not skip a missing preview");
                ShapeFixture(strip,mid,565+offset,91,54);
                full=new QuickBuy(strip,1080).Read(null,false,true);
                Assert(full!=null&&full.Item==first&&full.Following.Length==2&&full.Following[0]==mid&&full.Following[1]==last,
                    "ordered extended queue "+offset);
                Assert(new QuickBuy(strip,1080).Read().Following.Length==0,"manual preview opt out");
            }
        }
        ChooseShop(ShopMode.Queue);var empty=new PurchaseGoal(first,new HashSet<string>());
        double t=Now;
        AcceptShop(full,shopEpoch,t);Assert(Waiting&&!linkedPlan,"ignore one quickbuy frame");
        AcceptShop(full,shopEpoch,t+.5);Assert(linkedPlan&&planNext.Count==2&&planNext[0]==mid,"automatic plan");
        AcceptShop(empty,shopEpoch,t+1);Assert(linkedPlan,"one-frame obstruction");
        AcceptShop(empty,shopEpoch,t+1.5);Assert(!linkedPlan&&planNext.Count==0,"previous automatic previews retired");
        AcceptShop(full,shopEpoch,t+2);AcceptShop(full,shopEpoch,t+2.5);
        ExpireShop(t+5);Assert(Waiting&&!linkedPlan&&planNext.Count==0,"automatic preview expiry");
        Assert(QueueReview.Contains(mid.Name)&&QueueReview.Contains(last.Name),"read-only plan on focus change");
        AcceptShop(full,shopEpoch,t+5.1);AcceptShop(full,shopEpoch,t+5.6);
        planActions[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(!linkedPlan&&chosen==mid&&planNext.Count==1&&planNext[0]==last,"manual promotion keeps the final goal");
        ResetPlan();ChooseShop(ShopMode.Queue);
        EditPlan(alt);AcceptShop(full,shopEpoch,t+6);AcceptShop(full,shopEpoch,t+6.5);
        Assert(!linkedPlan&&planNext.Count==1&&planNext[0]==alt,"preserve manual picks");
        ResetPlan();autoPlan=false;
        AcceptShop(full,shopEpoch,t+7);AcceptShop(full,shopEpoch,t+7.5);
        Assert(!linkedPlan&&planNext.Count==0,"disabled follow");
        autoPlan=true;AcceptShop(full,shopEpoch,t+8);AcceptShop(full,shopEpoch,t+8.5);
        manualCash=true;balance=1500;
        Btn("ShopGoal").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Get<TextBox>("ShopQuery").Text="쿨다운";
        saleEntry.Text="1,600";SetSaleCredit(false);
        Assert(saleCredit==1600&&balance==1500&&goalCost==1600&&planNeeds[0].Text.Contains("100")&&
            saleResult.Text.Contains(3300.ToString("N0"))&&PlanHint.Contains("판매 후"),"refund separate from cash");
        Shot("shop-linked");
        Assert(Get<StackPanel>("SalePanel").ActualHeight<=49,"compact refund control");
        saleEntry.Text="-1";SetSaleCredit(false);Assert(saleCredit==1600,"invalid credit ignored");
        SetSaleCredit(true);Assert(saleCredit==0&&PlanHint.Contains(4900.ToString("N0")),"clear sale");
        Get<TextBox>("ShopQuery").Clear();ClosePanel();

        List<SeenPurchase> feed;
        using(var panel=new D.Bitmap(420,400))
        using(var popup=new D.Bitmap(320,230)){
            Assert(QuickBuy.ScanFeed(panel,popup).Count==0,"blank feed");
            using(var g=D.Graphics.FromImage(panel)){
                g.FillRectangle(D.Brushes.Linen,63,150,4,32);
                using(var red=new D.SolidBrush(D.Color.FromArgb(239,103,103)))g.FillRectangle(red,63,200,4,32);
            }
            ShapeFixture(panel,mid,160,166,26);ShapeFixture(panel,last,160,216,26);
            using(var g=D.Graphics.FromImage(popup))
            using(var plate=new D.SolidBrush(D.Color.FromArgb(173,124,70)))g.FillRectangle(plate,104,70,140,40);
            ShapeFixture(popup,alt,122,89,28);
            feed=QuickBuy.ScanFeed(panel,popup);
            Assert(feed.Count==3&&feed[0].Item==mid&&feed[0].Side==2&&feed[1].Item==last&&feed[1].Side==1&&
                feed[2].Item==alt&&feed[2].Side==0,"team stripes and teamless central purchase");
        }
        purchaseFilter=1;AcceptPurchases(feed,Now-1);Assert(PurchaseHint=="","single purchase frame");
        AcceptPurchases(feed,Now);Assert(PurchaseHint.Contains(last.Name)&&PurchaseHint.Contains("적팀"),"enemy purchase only");
        purchaseFilter=2;Assert(PurchaseHint=="","team filter hides old result");
        ClearShopIntel();AcceptPurchases(feed,Now-1);AcceptPurchases(feed,Now);
        Assert(PurchaseHint.Contains(mid.Name)&&PurchaseHint.Contains("아군"),"ally purchase only");
        purchaseFilter=3;Assert(PurchaseHint=="","suppressed purchase notifications");
        ResetShopIntel();Reset();purchaseFilter=oldFilter;autoPlan=oldLink;foreground=oldFocus;ChooseShop(previousMode,prevSelected);
        Console.WriteLine("Extended quickbuy, manual override, sale credit and visible purchase feed passed");
    }
 }
}
