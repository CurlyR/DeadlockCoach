using System;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    void CheckBrokerTiming(){
        var probe=new Coach();
        probe.Init(false);
        var alerts=probe.Btn("BrokerAlerts");
        Assert(!probe.BrokerAlertsEnabled(BrokerStartUtc.AddSeconds(-1))&&
               probe.BrokerAlertsEnabled(BrokerStartUtc)&&
               probe.BrokerAlertsEnabled(BrokerStopUtc.AddSeconds(-1))&&
               !probe.BrokerAlertsEnabled(BrokerStopUtc),"broker automatic holiday window");
        alerts.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(probe.BrokerAlertsEnabled(BrokerStopUtc.AddDays(1)),"broker force on");
        var card=CreateCard();
        var goal=(TextBlock)card.FindName("Goal");
        var left=(TextBlock)card.FindName("Left");
        for(int i=1;i<=4;i++){
            int t=420*i;
            Assert(BrokerNoticeTier(t-31)==0&&BrokerNoticeTier(t-30)==i&&
                   BrokerNoticeTier(t)==i&&BrokerNoticeTier(t+35)==i&&
                   BrokerNoticeTier(t+36)==0,"broker timing boundaries T"+i);
            probe.clock.Set(t,true,probe.Now);
            probe.PaintCard(card,t,false,false,false);
            Assert(goal.Text.Contains("브로커 T"+i)&&left.Text=="무료 1개","broker overlay T"+i);
            probe.PaintBrokerTiming(t);
            Assert(probe.Btn("BrokerBtn").Content.ToString().Contains("T"+i),"broker dashboard T"+i);
        }
        Assert(BrokerNoticeTier(0)==0&&BrokerNoticeTier(2100)==0,"no extra broker arrivals");
        probe.clock.Set(390,true,probe.Now);
        probe.PaintCard(card,390,false,false,false);
        Assert(left.Text=="30초 후"&&goal.Text.Contains("브로커 T1"),"broker countdown after manual adjustment");
        probe.PaintCard(card,390,true,false,false);
        Assert(!goal.Text.Contains("브로커"),"risk overrides broker");
        probe.clock.Set(840,true,probe.Now);
        probe.nextSlot=0;probe.slotDue[0]=885;
        probe.PaintCard(card,840,false,false,false);
        Assert(goal.Text.Contains("브로커 T2"),"broker arrival takes priority over later slot");
        probe.nextSlot=-1;probe.slotDue[0]=0;
        probe.rift.Sync(830);
        probe.PaintCard(card,840,false,false,false);
        Assert(probe.BrokerReminder(840)==0&&goal.Text.Contains("개방"),"rift overrides broker");
        probe.rift.Reset();
        probe.entered.Health=35;
        Assert(probe.BrokerReminder(840)==0,"broker hidden at low health");
        probe.entered.Health=-1;
        probe.foreground=probe.hudOn=probe.deathPlan=probe.showCombat=true;
        probe.respawnEnd=855;probe.deathSeen=probe.Now;
        Assert(probe.Respawning&&probe.BrokerReminder(840)==0,"broker hidden during respawn");
        probe.respawnEnd=-1;
        probe.combatWatch.Health(80,probe.Now-1);
        probe.combatWatch.Health(70,probe.Now);
        Assert(probe.InCombat&&probe.BrokerReminder(840)==0,"broker hidden in combat");
        probe.ClearCombat();
        probe.clock.Set(420,false,probe.Now);
        Assert(probe.BrokerReminder(420)==0,"no broker on pause");
        probe.clock.Reset();
        Assert(probe.BrokerReminder(420)==0,"no broker after reset");
        double now=probe.Now;
        probe.clock.Observe(415,now-5,true);
        probe.clock.Observe(416,now-4,true);
        Assert(probe.clock.Synced&&probe.BrokerReminder(420)==0,"stale OCR mutes broker");
        probe.clock.SetFocused(false,now-3);
        probe.clock.SetFocused(true,now-2);
        probe.clock.Observe(419,now-1,true);
        Assert(probe.BrokerReminder(420)==0,"no broker on first read after tab switch");
        probe.clock.Observe(420,now,true);
        Assert(probe.BrokerReminder(420)==1,"broker synced to OCR clock");
        probe.clock.SetFocused(false,now);
        Assert(probe.BrokerReminder(420)==0,"no broker during focus loss");
        alerts.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(!probe.BrokerAlertsEnabled(BrokerStartUtc),"broker force off");
        alerts.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(probe.BrokerAlertsEnabled(BrokerStartUtc)&&!probe.BrokerAlertsEnabled(BrokerStopUtc),"broker auto restored");
        probe.win.Close();
    }
 }
}
