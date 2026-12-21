using System;

namespace LaneCoach {
 partial class Coach {
    void CheckFocusClock(){
        var c=new MatchClock();
        Assert(c.SetFocused(true,0),"initial focus");
        c.Observe(419,0,true);c.Observe(420,.9,true);
        int gen=c.Generation;
        Assert(c.Synced&&!c.Lost(1),"first automatic sync");
        Assert(c.SetFocused(false,1.4)&&c.Generation!=gen,"focus invalidates pending reads");
        Assert(!c.SetFocused(false,3)&&c.Lost(3)&&!c.Game,"unfocused stays lost");
        c.Observe(421,1.3,true,1.7);
        Assert(c.Time(80)==420&&!c.Game,"late sample cannot restart a hidden match");
        Assert(c.SetFocused(true,81)&&c.Reconnecting,"regain focus");
        c.Observe(3,80.9,true,81.1);
        c.Observe(554,81,true);
        Assert(c.Time(82)==420&&c.Lost(82),"one bad read on return");
        c.Observe(502,82,true);
        c.Observe(503,83,true);
        Assert(c.Time(83)==503&&!c.Reconnecting&&!c.Lost(83),"long switch resync");
        c.Observe(504,84,true,87);
        Assert(c.Time(88)==508&&c.Lost(88.01),"delayed result does not refresh stale timer");
        c.Observe(508,88.1,false);
        Assert(!c.Game&&c.Time(101)==508,"blur without explicit focus tick");
        c.SetFocused(true,101);
        c.Observe(999,101,true);c.Observe(999,102,true);c.Observe(999,103,true);
        Assert(c.Lost(103)&&c.Time(103)==508,"impossible static reading");
        c.Observe(507,104,true);c.Observe(507,105,true);c.Observe(507,106,true);
        Assert(c.Paused&&!c.Lost(106)&&c.Time(107)==507,"game paused while away");
        c.Observe(508,107,true);
        Assert(!c.Paused&&c.Time(108)==509,"game unpaused");
        c.SetFocused(false,108);c.SetFocused(true,108.2);
        c.Observe(509,108.3,true);
        c.SetFocused(false,108.4);c.SetFocused(true,108.6);
        c.Observe(510,109.3,true);
        Assert(c.Reconnecting,"cannot combine samples across fast focus switches");
        c.Observe(511,110.2,true);
        Assert(!c.Lost(110.2)&&c.Time(110.2)==511,"short switch resync");
        c.SetFocused(false,111);c.SetFocused(true,501);
        c.Observe(5,501,true);c.Observe(6,502,true);
        Assert(c.Time(502)==6&&!c.Lost(502),"new match while away");
        c.Set(27,true,503);
        c.SetFocused(true,503);c.SetFocused(false,504);
        Assert(c.Time(515)==39&&c.Manual&&c.Running,"manual clock runs in background");
        c.Toggle(515);c.SetFocused(true,517);
        Assert(c.Time(518)==39&&!c.Running,"manual pause stays paused");
        c.Reset();
        Assert(!c.Reconnecting&&!c.Synced&&c.Time(520)==0,"reset clears held state");
        c.Observe(35,521,true);c.Observe(36,522,true);
        c.Observe(637,523,true);c.Observe(638,524,true);
        Assert(c.Time(524)==38,"brief implausible minute change blocked");
        c.Observe(639,525,true);c.Observe(640,526,true);
        Assert(c.Time(526)==640,"sustained minute correction accepted");
        Console.WriteLine("Clock focus-loss, delayed OCR and re-entry tests passed");
    }
 }
}
