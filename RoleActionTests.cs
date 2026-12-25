using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    void CheckRoleActions(){
        var c=new Coach();c.Init(false);c.CreateOverlay();c.SetOverlay(true);
        var pos=new OverlayLayout(new System.Drawing.Rectangle(0,0,1920,1080),initialMap);
        try{
            c.draftMode.SelectedIndex=3;
            c.clock.Set(480,true,c.Now);c.Render(true);
            c.pickedHero=c.builds[0];
            Assert(c.ActionHeroId==0&&!c.TryRoleNotice(480)&&c.Txt("LanePrompt").Text.Contains("역할별"),
                "browsing a build never sets my role");
            c.AcceptHero(13,c.Now-.5);c.AcceptHero(13,c.Now);c.PaintLanePanel(480);
            Assert(c.ActionHeroId==13&&c.RoleMoment(479)==RoleStep.None&&c.RoleMoment(480)==RoleStep.Rotate,
                "role advice starts at the end of lane coaching");
            c.lanePicks[0]=1;Assert(c.ActionHeroId==1,"explicit self overrides HUD");
            c.lanePicks[0]=0;c.heroSignal.Expire(c.Now+23);
            Assert(c.LaneId(0)==13&&c.ActionHeroId==0,"do not use remembered portrait after expiry");

            foreach(string role in c.roles.Keys){
                var h=c.builds.First(hero=>c.lessons[hero.Id].Role==role);
                c.lanePicks[0]=h.Id;
                int[] times={480,760,1300,1900,600,1050,850};
                for(int i=0;i<times.Length;i++){
                    int s=times[i];
                    c.clock.Set(s,true,c.Now);
                    if(s==1050)c.objectives.Record(3,660,1);
                    if(s==850){c.entered.Allies=9500;c.entered.Enemies=10000;}
                    c.PaintLanePanel(s);
                    c.PositionOverlay(pos,1,s);
                    Assert(c.RoleMoment(s)==(RoleStep)i&&c.Txt("LaneTitle").Text=="역할별 운영"&&
                        c.laneStrip.Visibility==Visibility.Visible&&
                        c.laneStripHead.Text.Contains(role)&&c.laneStripHead.Text.Contains(h.Korean)&&
                        c.laneStripText.Text==roleMoves[role][i]&&c.laneLines[1].Text==c.laneStripText.Text&&
                        c.Txt("LanePlanTitle").Text.Contains(role)&&c.Txt("LaneTarget").Text==roleTopics[i]&&
                        c.laneTitles[1].Text=="지금","role action on board and HUD "+role+" "+s);
                    c.objectives.Reset();c.entered.Allies=c.entered.Enemies=-1;
                }
            }
            c.lanePicks[0]=13;c.clock.Set(480,true,c.Now);c.Render(true);
            c.Shot("role-dashboard");c.PositionOverlay(pos,1,480);
            Assert(c.laneStrip.Visibility==Visibility.Visible&&
                Canvas.GetTop(c.laneStrip)+c.laneStrip.Height<Canvas.GetTop(c.liveCard),"role strip clears the card");
            c.RenderShot(c.laneStrip,392,54,"role-action");
            c.foreground=true;
            c.showingRisk=true;Assert(!c.TryRoleNotice(480),"risk first");c.showingRisk=false;
            c.tabHeld=true;Assert(!c.TryRoleNotice(480),"Tab");c.tabHeld=false;
            c.mapPaused=true;Assert(!c.TryRoleNotice(480),"map paused");c.mapPaused=false;
            c.entered.Health=35;Assert(!c.TryRoleNotice(480),"low health");c.entered.Health=-1;
            c.returning=1;Assert(!c.TryRoleNotice(480),"return first");c.returning=-1;
            c.combatWatch.Health(95,c.Now-.5);c.combatWatch.Health(70,c.Now);
            Assert(!c.TryRoleNotice(480),"combat");c.ClearCombat();
            c.deathSeen=c.Now;c.respawnEnd=520;Assert(!c.TryRoleNotice(480),"death");c.respawnEnd=-1;
            c.liveBrokerOffer=new DraftRead();Assert(!c.TryRoleNotice(480),"broker");c.ClearLaneBroker();
            c.objectives.Record(3,480,1);Assert(!c.TryRoleNotice(482),"crystal landing");c.objectives.Reset();
            c.clock.Set(480,false,c.Now);Assert(!c.TryRoleNotice(480),"paused");
            c.clock.Set(480,true,c.Now);c.draftMode.SelectedIndex=4;
            Assert(c.TryRoleNotice(480),"ranked also uses role actions");
            c.PaintLanePanel(479);
            Assert(c.Txt("LaneTitle").Text=="라인전 분석"&&c.laneTitles[1].Text=="공격"&&
                c.laneLines[1].Text==c.lanePlan.Engage,"restore lane panel on rewind");
            c.draftMode.SelectedIndex=1;Assert(!c.TryRoleNotice(480),"no role cue during Brawl");
            Console.WriteLine("Post-lane actions for six roles, seven situations, dashboard and HUD priority passed");
        }finally{c.overlay.Close();c.win.Close();}
    }
 }
}
