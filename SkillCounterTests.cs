using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckSkillCounters(){
        var c=new Coach();c.Init(false);
        try{
            Assert(c.skillBook.Count==44&&c.builds.All(h=>c.skillBook[h.Id].Length==2),"two skill answers per hero");
            string source=ResourceText("skill-counters.tsv");
            foreach(string bad in new[]{source+"\n"+source,source.Replace("1378931225","0"),source.Substring(source.IndexOf('\n')+1)}){
                try{ReadSkillCounters(bad,c.lessons);throw new Exception("accepted broken counter table");}
                catch(InvalidDataException){}
            }
            foreach(var pair in c.skillBook){
                var card=c.SkillCard(pair.Key);
                var body=(StackPanel)card.Child;
                card.Measure(new Size(420,155));card.Arrange(new Rect(0,0,420,155));card.UpdateLayout();
                Assert(body.DesiredSize.Height<=card.Height-10,"two skill rows fit in card");
                foreach(var button in body.Children.OfType<Button>()){
                    var a=(SkillAnswer)button.Tag;
                    Assert(a.Hero==pair.Key&&a.Title.Length>3&&a.Item.Price>0&&a.Timing.Length>6,"valid skill answer");
                    var labels=(StackPanel)button.Content;
                    Assert(labels.ActualWidth<=button.ActualWidth-2&&labels.ActualHeight<=button.ActualHeight-2,"skill labels fit");
                }
            }
            c.lanePicks[0]=17;
            var frame=TestLineup(17,18,35,58,7,84,13,15,2,11,3,6);
            c.AcceptTop(frame,0,0);c.AcceptTop(frame,0,.5);
            c.clock.Set(132,true,c.Now);
            c.AcceptTop(frame,132,1);
            Assert(!c.UsingSkillCounters,"no counter from lobby or one sample");
            c.AcceptTop(frame,132,1.5);
            Assert(c.counterEnemies.SequenceEqual(frame.Heroes.Skip(6))&&c.LaneEnemy(13)&&c.LaneEnemy(15),"six confirmed opponents only");
            Assert(c.Coverage(3731635960)==3&&c.CounterFit(3731635960)==5&&c.MatchSkill(3731635960).Hero==15,"shared dispel and lane priority");
            Assert(c.CounterReason(1378931225).Contains("탄무")&&c.CounterReason(1378931225).Contains("총탄"),"Haze gun immunity caveat");
            c.BreakTopBar();c.PaintLanePanel(132);
            Assert(c.counterEnemies.Count==6,"keep confirmed lineup across focus changes");
            c.lanePicks[3]=16;c.PaintLanePanel(132);
            Assert(c.CounterHasEnemy(16)&&!c.CounterHasEnemy(15)&&c.CounterHasEnemy(6),"lane correction replaces correct enemy");
            c.lanePicks[3]=0;c.PaintLanePanel(132);
            c.OpenCounters();c.TogglePriority(2);
            Assert(c.SkillOrder().Take(3).SequenceEqual(new[]{2,13,15})&&c.CounterFit(1254091416)==6,"pin before both lane enemies");
            Assert(c.CounterKind(1254091416).Contains("세븐")&&c.CounterReason(1254091416).Contains("2초"),"channel interruption delay");
            c.Shot("skill-counters");
            var first=(Border)c.counterResults.Children[0];
            Assert((int)first.Tag==2&&c.counterHead.Text.Contains("3명"),"priority and shared response visible");
            foreach(var screen in new[]{new D.Rectangle(0,0,1920,1080),new D.Rectangle(-2560,50,2560,1440),new D.Rectangle(50,90,1280,720)}){
                var dock=SkillDock(screen,6).Value;
                Assert(dock.Right<screen.Left+screen.Width*.17&&dock.Bottom<screen.Top+screen.Height*.55,"avoid scoreboard and stat popup");
            }
            Assert(!SkillDock(new D.Rectangle(0,0,1440,1080),6).HasValue,"narrow fallback");
            var ids=c.SkillOrder().ToArray();
            c.RenderShot(c.SkillRail(ids,false),SkillRailWidth,SkillRailHeader+6*SkillRailRow,"skill-counter-tab");
            c.RenderShot(c.SkillRail(ids,true),SkillRailWidth*2,SkillRailRow,"skill-counter-narrow");
            var action=(Button)((StackPanel)first.Child).Children[1];var prior=c.goal;
            action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!c.ViewingCounters&&c.Get<TextBox>("ShopQuery").Text==((SkillAnswer)action.Tag).Item.Name&&prior==c.goal,"search only");
            c.ClosePanel();c.showOnGame=true;c.tabHeld=true;
            var client=new D.Rectangle(-6000,-6000,1920,1080);
            c.UpdateDraft(true,client,c.Now);
            Assert(c.draftOverlay!=null&&c.draftOverlay.IsVisible&&!c.draftOverlay.IsHitTestVisible&&
                c.draftOverlayKey.StartsWith("skill-counter/"),"Tab displays a click-through counter list");
            var previous=c.draftOverlay.Content;
            c.UpdateDraft(true,client,c.Now);
            Assert(c.draftOverlay.Content==previous,"same roster reuses Tab content");
            c.UpdateDraft(false,client,c.Now);
            Assert(!c.draftOverlay.IsVisible,"focus loss hides counters");
            c.UpdateDraft(true,client,c.Now);c.tabHeld=false;c.UpdateDraft(false,client,c.Now);
            Assert(!c.draftOverlay.IsVisible&&c.counterEnemies.Count==6,"hide without losing roster");
            c.OpenCounters();c.PickEnemy(2);c.PaintLanePanel(132);
            Assert(c.manualCounters&&c.counterEnemies.Count==5&&c.priorityEnemy==0,"manual removal survives sync");
            c.autoFoesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(c.counterEnemies.Count==6&&!c.manualCounters&&c.UsingSkillCounters,"resume automatic roster");
            c.counterIssues[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(!c.SkillMode&&c.MatchSkill(1378931225)==null,"general combination view stays independent");
            c.skillChip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));c.ResetTopBar();
            Assert(c.SkillMode&&c.counterEnemies.Count==0,"clear roster after match");
            c.ClosePanel();c.draftMode.SelectedIndex=1;
            c.AcceptTop(frame,132,3);c.AcceptTop(frame,132,3.5);
            Assert(c.DraftActive&&!c.UsingSkillCounters,"no lane portraits in Brawl");
            c.SetCounterEnemies(new[]{13});c.ResetTopBar();
            Assert(c.CounterFit(1378931225)==4&&c.MatchSkill(1378931225).Hero==13,"manual Brawl counter");
            Assert(c.BestDraft(new uint[]{2739107182,1378931225,2163598980},id=>false,17)==1378931225,
                "Brawl comparison prefers a matching counter when offered");
            c.ResetCounters();
            Assert(!c.manualCounters&&c.priorityEnemy==0&&!c.UsingSkillCounters,"new game starts clean");
        }finally{c.win.Close();}
        Console.WriteLine("Skill counters passed for 44 heroes, 88 abilities, roster, pin, filters, shop, Tab and reset");
    }
 }
}
