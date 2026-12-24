using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Linq;

namespace LaneCoach {
 partial class Coach {
    void CheckHeroGuide(){
        var c=new Coach();c.Init(false);c.OpenBuilds();
        c.Shot("guide-roster");
        var grid=c.Get<WrapPanel>("BuildHeroes");var scroll=c.Get<ScrollViewer>("RosterScroll");
        Assert(c.lessons.Count==44&&c.roles.Count==6&&grid.ActualHeight<=432&&scroll.ScrollableHeight==0,"full roster fits without a guide");
        var expectedRoles=new[]{"하드캐리","소프트캐리","프론트라인","암살자","픽","서포터"};
        Assert(expectedRoles.All(role=>c.roles.ContainsKey(role)&&c.lessons.Values.Any(h=>h.Role==role)),"all six recommended roles");
        Assert(c.lessons[1].Role=="하드캐리"&&c.lessons[1].Group=="지속 사격","Infernus role does not replace Brawl style");
        for(int i=0;i<c.builds.Count;i++){
            var h=c.builds[i];
            ((Button)grid.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            c.win.UpdateLayout();
            var view=(FrameworkElement)c.win.Content;
            view.Measure(new Size(c.win.Width,c.win.Height));view.Arrange(new Rect(0,0,c.win.Width,c.win.Height));view.UpdateLayout();
            var role=c.lessons[h.Id].Role;
            var plan=c.roles[role];
            Assert(c.displayHero==h&&c.Txt("HeroGuideName").Text==h.Korean&&c.Txt("HeroRole").Text.Contains(role),"hero guide selection");
            var roleHeader=c.Txt("RoleTitle");
            Assert(plan.Length==4&&roleHeader.Text.Contains(role)&&roleHeader.Text.Contains(plan[0])&&
                roleHeader.DesiredSize.Width+10<c.Btn("RoleSource").TranslatePoint(new Point(),roleHeader).X,"mission fits "+role);
            Assert(c.Get<UniformGrid>("HeroSkills").Children.Count==4&&c.Get<StackPanel>("RoleLines").Children.Count==3,"four skills and three phases");
            Assert(c.Get<StackPanel>("BuildPane").ActualHeight<840&&c.Get<WrapPanel>("BuildOptions").Children.Count==h.Choices.Length,"copy controls in view");
            foreach(Border card in c.Get<UniformGrid>("HeroSkills").Children){
                var effect=(TextBlock)((StackPanel)card.Child).Children[1];
                Assert(effect.ActualWidth<=card.ActualWidth-20,"effect fits "+h.Korean);
            }
            foreach(var block in c.Get<StackPanel>("HeroPlans").Children.OfType<Border>())
                Assert(((TextBlock)block.Child).ActualHeight<=52,"tip fits "+h.Korean);
            int phase=0;
            foreach(Grid stage in c.Get<StackPanel>("RoleLines").Children){
                var advice=(TextBlock)stage.Children[1];
                Assert(advice.Text==plan[++phase]&&advice.ActualWidth<=stage.ActualWidth-90,"phase fits "+h.Korean);
            }
            if(h.Id==1)c.Shot("guide-infernus");
            if(h.Id==76)c.Shot("guide-graves");
            if(h.Id==13)c.Shot("guide-haze");
        }
        c.Btn("FullRoster").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(c.displayHero==null&&c.Get<Border>("HeroBox").Visibility==Visibility.Collapsed&&grid.Children.Count==44,"return to roster");
        c.Get<TextBox>("BuildQuery").Text="ㅎㅇㅈ";
        Assert(c.displayHero!=null&&c.displayHero.Id==13&&c.Txt("HeroSummary").Text==c.lessons[13].Overview,"initials select hero details");
        var peers=c.Get<WrapPanel>("SimilarList");
        Assert(peers.Children.Count>0,"same-role comparison after a unique search");
        ((Button)peers.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(c.displayHero.Id!=13&&c.lessons[c.displayHero.Id].Role==c.lessons[13].Role&&grid.Children.Count==44,"switch via role");
        c.Get<TextBox>("BuildQuery").Text="99999999";
        Assert(c.Get<Border>("RoleBox").Visibility==Visibility.Collapsed&&c.Get<UniformGrid>("HeroSkills").Children.Count==0,"no stale guidance");
        c.Btn("RoleOverviewBtn").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        c.Shot("guide-roles");
        Assert(c.roleCards.Children.Count==6&&c.Get<StackPanel>("RolesPane").Visibility==Visibility.Visible&&
            c.Get<Border>("ModalCard").ActualHeight<850,"all six role summaries fit");
        var links=new System.Collections.Generic.List<Button>();
        foreach(Border card in c.roleCards.Children){
            var body=(StackPanel)card.Child;
            var role=(string)card.Tag;
            Assert(((TextBlock)body.Children[1]).Text==c.roles[role][0]&&body.ActualHeight<=card.ActualHeight-20,"role mission "+role);
            foreach(Grid row in body.Children.OfType<Grid>().Skip(1))
                Assert(((TextBlock)row.Children[1]).ActualWidth<=row.ActualWidth-67,"overview fits "+role);
            var group=(StackPanel)body.Children.OfType<Viewbox>().Single().Child;
            var buttons=group.Children.OfType<Button>().ToList();
            Assert(buttons.All(b=>c.lessons[((BuildHero)b.Tag).Id].Role==role),"correct role links "+role);
            links.AddRange(buttons);
        }
        Assert(links.Count==44&&links.Select(b=>b.Tag).Distinct().Count()==44,"overview has every hero once");
        links.Single(b=>((BuildHero)b.Tag).Id==1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(c.BrowsingBuilds&&c.displayHero.Id==1&&c.Txt("HeroRole").Text.Contains("하드캐리")&&
               peers.Children.Count==c.lessons.Values.Count(h=>h.Role=="하드캐리")-1,"role overview to filtered hero guide");
        c.OpenRoles();Assert(c.roleCards.Children.Count==6,"overview does not duplicate cards on reopen");
        c.win.Close();Console.WriteLine("All 44 hero guides, 176 skills, 6 roles, missions, live selection and layout passed");
    }
 }
}
