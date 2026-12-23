using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    void CheckCounterCoach(){
        var c=new Coach();
        c.Init(false);
        Assert(enemyTraits.Count==c.builds.Count&&c.builds.All(h=>enemyTraits.ContainsKey(h.Id)&&c.CounterHints(h.Id).Length==2),"every hero has two matchup hints");
        Assert(responses.All(r=>r.Item!=null&&r.Item.Price>0)&&responses.Select(r=>r.Id).Distinct().Count()==responses.Length,"counter catalogue uniquely linked to shop");
        c.Btn("CounterBtn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(c.ViewingCounters&&c.counterTiles.Count==44&&c.CounterHints(0).Length==0,"empty counter panel");
        c.counterQuery.Text="ㅎㅇㅈ";
        Assert(c.counterTiles[13].Visibility==Visibility.Visible&&c.counterTiles[15].Visibility==Visibility.Collapsed,"counter search by initials");
        c.SetCounterEnemies(new[]{13,3,6,12,2,7,6,87,0});
        Assert(c.counterEnemies.Count==6&&!c.CounterHasEnemy(87)&&c.CounterHasEnemy(13)&&c.counterQuery.Text=="","valid unique lineup, max six");
        c.counterTiles[15].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(!c.CounterHasEnemy(15)&&c.counterLine.Text.Contains("교체"),"no silent replacement");
        c.CounterStatus();
        c.manualCash=true;c.balance=2450;c.PaintCounters();
        c.Shot("counter");
        Assert(c.counterResults.Children.Count==6&&c.Get<StackPanel>("CounterPane").ActualHeight<=755,"counter layout");
        Assert(c.counterResults.Children.Cast<Border>().All(b=>b.TranslatePoint(new Point(b.ActualWidth,b.ActualHeight),c.counterResults).Y<=311),"all recommendations fit");
        Assert(c.CounterFit(3696726732)>0&&c.CounterFit(0)==0&&c.counterWallet.Text.Contains(2450.ToString("N0")),"counter fit and cash");
        c.counterIssues[1+(int)Threat.Heal].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        c.Shot("counter-filter");
        Assert(c.CounterFit(2603935618)==3&&c.CounterFit(3696726732)==3&&c.CounterFit(3140772621)==0&&c.CounterReason(2603935618).Contains("회복"),"manual issue takes priority");
        c.manualCash=false;c.InvalidateWallet();c.PaintCounters();
        Assert(c.counterCash==-1,"expired wallet clears quote");
        c.goodBalance=c.Now;c.balance=2400;c.RememberCounterCash(false,c.Now);c.InvalidateWallet();c.PaintCounters();
        Assert(c.counterCash==2400&&!c.HasCash&&c.counterWallet.Text.Contains("전환 직전"),"labelled last budget only for counter");
        c.previousCashUntil=c.Now-1;c.PaintCounters();
        Assert(c.counterCash==-1,"expired last budget removed");
        var earlier=c.goal;var mode=c.shopMode;
        var first=(Border)c.counterResults.Children[0];
        var action=(Button)((Grid)((StackPanel)first.Child).Children[3]).Children[1];
        action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(c.Get<TextBox>("ShopQuery").Text=="치유 억제"&&c.goal==earlier&&c.shopMode==mode&&!c.ViewingCounters,"shop search does not change queue");
        c.ClosePanel();c.ResetCounters();
        Assert(c.counterEnemies.Count==0&&c.CounterFit(2603935618)==0,"counter reset");
        c.win.Close();
        Console.WriteLine("Counter roster, situation, wallet, hint, navigation and layout checks passed");
    }
 }
}
