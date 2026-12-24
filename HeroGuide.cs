using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 sealed class HeroLesson {
    internal readonly int Id;
    // Group is the combat style used by the Brawl tie-breaker. Role is the
    // recommended responsibility for a first Standard or Ranked match.
    internal readonly string Group, Role, Specialty, Overview, Playing, Against, Guide, Wiki;
    internal readonly string[] Names=new string[4],Effects=new string[4];
    internal HeroLesson(string row){
        string[] p=row.Split('\t');
        if(p.Length!=17||p.Any(String.IsNullOrWhiteSpace)||
           !p[14].StartsWith("https://mobalytics.gg/deadlock/",StringComparison.Ordinal)||
           !p[15].StartsWith("https://deadlock.wiki/",StringComparison.Ordinal))throw new InvalidDataException("hero-guide.tsv");
        Id=int.Parse(p[0]);Group=p[1];Specialty=p[2];Overview=p[3];Playing=p[4];Against=p[5];
        for(int i=0;i<4;i++){Names[i]=p[i*2+6];Effects[i]=p[i*2+7];}
        Guide=p[14];Wiki=p[15];Role=p[16];
    }
 }
 partial class Coach {
    const string RoleGuideUrl="https://www.deadlockatlas.com/en/guides/deadlock-teamfight-guide";
    readonly Dictionary<int,HeroLesson> lessons=new Dictionary<int,HeroLesson>();
    readonly Dictionary<string,string[]> roles=new Dictionary<string,string[]>();
    void InitHeroGuide(){
        foreach(string line in ResourceText("role-guide.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            string[] p=line.Split('\t');
            if(p.Length!=5||p.Any(String.IsNullOrWhiteSpace))throw new InvalidDataException("role-guide.tsv");
            roles.Add(p[0],p.Skip(1).ToArray());
        }
        foreach(string line in ResourceText("hero-guide.tsv").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            var entry=new HeroLesson(line);
            if(!roles.ContainsKey(entry.Role))throw new InvalidDataException("Unknown role");
            lessons.Add(entry.Id,entry);
        }
        if(lessons.Count!=builds.Count||builds.Any(h=>!lessons.ContainsKey(h.Id)))throw new InvalidDataException("Missing hero");
        Bind("FullRoster",FullRoster);
        Bind("RoleSource",()=>OpenLesson(0));
        Bind("HeroPlaySource",()=>OpenLesson(1));
        Bind("HeroSkillSource",()=>OpenLesson(2));
    }
    void FullRoster(){
        followHero=false;
        var q=Get<TextBox>("BuildQuery");
        if(q.Text=="")ShowHeroes(null);else q.Clear();
        q.Focus();
    }
    void OpenLesson(int source){
        if(displayHero==null)return;
        var lesson=lessons[displayHero.Id];
        string url=source==0?RoleGuideUrl:source==1?lesson.Guide:lesson.Wiki;
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch(System.ComponentModel.Win32Exception){Txt("BuildResult").Text="브라우저에서 열 수 없어요.  "+url;}
    }
    static Border SkillCell(int slot,HeroLesson entry){
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var title=Row(36,-1);
        var ink=slot==3?gold:green;
        var n=Text((slot+1).ToString(),15,ink,true);n.HorizontalAlignment=HorizontalAlignment.Center;
        Add(title,new Border{CornerRadius=new CornerRadius(5),Width=25,Height=24,Background=B(slot==3?"4B392B":"255044"),Child=n,
            HorizontalAlignment=HorizontalAlignment.Left},0);
        Add(title,Text(entry.Names[slot],16,white,true),1);
        stack.Children.Add(title);
        var detail=Text(entry.Effects[slot],14,B("CBDEDD"));
        detail.Margin=new Thickness(0,6,0,0);
        stack.Children.Add(detail);
        return new Border{Background=B("1B3033"),CornerRadius=new CornerRadius(8),Padding=new Thickness(11,5,10,5),
            Margin=new Thickness(4),Child=stack,ToolTip=(slot==3?"궁극기":"스킬 "+(slot+1))+"  ·  "+entry.Names[slot]+"\n"+entry.Effects[slot]};
    }
    void ShowPeers(BuildHero hero){
        var panel=Get<StackPanel>("SimilarHeroes");
        var list=Get<WrapPanel>("SimilarList");list.Children.Clear();
        bool one=hero!=null&&Get<WrapPanel>("BuildHeroes").Children.Count==1;
        panel.Visibility=one?Visibility.Visible:Visibility.Collapsed;
        Get<ScrollViewer>("RosterScroll").Height=hero==null?Double.NaN:one?72:288;
        if(!one)return;
        var role=lessons[hero.Id].Role;
        Txt("SimilarTitle").Text="같은 역할의 다른 영웅  ·  "+role;
        foreach(var other in builds.Where(x=>x!=hero&&lessons[x.Id].Role==role)){
            var content=new StackPanel{Width=145};
            content.Children.Add(Text(other.Korean,16,white,true));
            content.Children.Add(Text(lessons[other.Id].Specialty,14,grey));
            var button=new Button{Content=content,Width=168,Height=62,Padding=new Thickness(5),Margin=new Thickness(0,2,9,6),
                Background=B("1E3135"),ToolTip=lessons[other.Id].Overview};
            button.Click+=delegate{Get<TextBox>("BuildQuery").Clear();ShowHeroes(other);};
            list.Children.Add(button);
        }
    }
    void ShowHeroGuide(BuildHero hero,int index){
        var scroller=Get<ScrollViewer>("RosterScroll");
        var pane=Get<Border>("HeroBox");var stages=Get<Border>("RoleBox");
        var skills=Get<System.Windows.Controls.Primitives.UniformGrid>("HeroSkills");
        var plans=Get<StackPanel>("HeroPlans");var lines=Get<StackPanel>("RoleLines");
        skills.Children.Clear();plans.Children.Clear();lines.Children.Clear();
        pane.Visibility=stages.Visibility=hero==null?Visibility.Collapsed:Visibility.Visible;
        ShowPeers(hero);
        if(hero==null){scroller.ScrollToTop();return;}
        var h=lessons[hero.Id];
        Txt("HeroGuideName").Text=hero.Korean;
        var plan=roles[h.Role];
        Txt("HeroRole").Text=h.Role+"  ·  "+h.Specialty;
        Txt("HeroRole").ToolTip="추천 역할  ·  "+h.Role+"\n"+plan[0]+"\n빌드와 아군 조합에 따라 역할이 달라질 수 있어요.";
        Txt("HeroSummary").Text=h.Overview;
        Txt("RoleTitle").Text=h.Role+"  ·  "+plan[0];
        Txt("RoleTitle").ToolTip="일반전과 랭크전에서 처음 맡기 좋은 역할이에요. 빌드와 조합에 따라 달라져요.";
        for(int i=0;i<4;i++)skills.Children.Add(SkillCell(i,h));
        for(int i=0;i<2;i++){
            var title=Text(i==0?"직접 플레이할 때":"상대할 때",15,i==0?green:gold,true);
            title.Height=26;plans.Children.Add(title);
            var tip=Text(i==0?h.Playing:h.Against,16,white);
            tip.TextWrapping=TextWrapping.Wrap;tip.LineHeight=23;tip.Width=612;tip.HorizontalAlignment=HorizontalAlignment.Left;
            var block=new Border{Height=52,Child=tip};
            tip.VerticalAlignment=VerticalAlignment.Top;
            plans.Children.Add(block);
        }
        for(int i=0;i<3;i++){
            var r=Row(90,-1);r.Height=29;
            Add(r,Text(new[]{"초반 라인전","중반 운영","한타"}[i],15,i==2?gold:green,true),0);
            Add(r,Text(plan[i+1],15,B("DEE9E6")),1);lines.Children.Add(r);
        }
        // Keep the selected row visible after a sort or automatic hero change.
        double rowY=(index/4)*72.0;
        if(rowY<scroller.VerticalOffset)scroller.ScrollToVerticalOffset(rowY);
        else if(rowY+72>scroller.VerticalOffset+288)scroller.ScrollToVerticalOffset(rowY+72-288);
    }
 }
}
