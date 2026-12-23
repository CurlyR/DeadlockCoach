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
        Assert(c.lessons.Count==44&&c.roles.Count==8&&grid.ActualHeight<=432&&scroll.ScrollableHeight==0,"full roster fits without a guide");
        for(int i=0;i<c.builds.Count;i++){
            var h=c.builds[i];
            ((Button)grid.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            c.win.UpdateLayout();
            var view=(FrameworkElement)c.win.Content;
            view.Measure(new Size(c.win.Width,c.win.Height));view.Arrange(new Rect(0,0,c.win.Width,c.win.Height));view.UpdateLayout();
            Assert(c.displayHero==h&&c.Txt("HeroGuideName").Text==h.Korean&&c.Txt("RoleTitle").Text.Contains(c.lessons[h.Id].Group),"hero guide selection");
            Assert(c.Get<UniformGrid>("HeroSkills").Children.Count==4&&c.Get<StackPanel>("RoleLines").Children.Count==3,"four skills and three phases");
            Assert(c.Get<StackPanel>("BuildPane").ActualHeight<840&&c.Get<WrapPanel>("BuildOptions").Children.Count==h.Choices.Length,"copy controls in view");
            foreach(Border card in c.Get<UniformGrid>("HeroSkills").Children){
                var effect=(TextBlock)((StackPanel)card.Child).Children[1];
                Assert(effect.ActualWidth<=card.ActualWidth-20,"effect fits "+h.Korean);
            }
            foreach(var block in c.Get<StackPanel>("HeroPlans").Children.OfType<Border>())
                Assert(((TextBlock)block.Child).ActualHeight<=52,"tip fits "+h.Korean);
            foreach(Grid stage in c.Get<StackPanel>("RoleLines").Children)
                Assert(((TextBlock)stage.Children[1]).ActualWidth<=stage.ActualWidth-90,"phase fits "+h.Korean);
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
        Assert(c.displayHero.Id!=13&&c.lessons[c.displayHero.Id].Group==c.lessons[13].Group&&grid.Children.Count==44,"switch via role");
        c.Get<TextBox>("BuildQuery").Text="99999999";
        Assert(c.Get<Border>("RoleBox").Visibility==Visibility.Collapsed&&c.Get<UniformGrid>("HeroSkills").Children.Count==0,"no stale guidance");
        c.win.Close();Console.WriteLine("All 44 hero guides, 176 skills, 8 roles, live selection and layout passed");
    }
 }
}
