using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace LaneCoach {
 partial class Coach {
    static readonly string[] overviewRoles={"하드캐리","소프트캐리","프론트라인","암살자","픽","서포터"};
    UniformGrid roleCards;

    void InitRoleOverview(){
        Bind("RoleOverviewBtn",OpenRoles);
        var pane=Get<StackPanel>("RolesPane");
        var intro=Row(-1,-1);intro.Height=40;
        Add(intro,Text("일반전과 랭크전의 입문자용 분류예요. 빌드와 조합에 따라 역할이 달라져요.",15,grey),0);
        var hint=Text("영웅 이름을 누르면 스킬과 상대법, 추천 빌드를 볼 수 있어요.",15,green);
        hint.HorizontalAlignment=HorizontalAlignment.Right;Add(intro,hint,1);
        pane.Children.Add(intro);
        roleCards=new UniformGrid{Rows=3,Columns=2,Height=660,Margin=new Thickness(-6,0,-6,0)};
        pane.Children.Add(roleCards);
    }

    void OpenRoles(){
        Modal("RolesPane","여섯 역할과 운영법");
        if(roleCards.Children.Count!=0)return;
        foreach(string role in overviewRoles)roleCards.Children.Add(RoleCard(role));
    }

    Border RoleCard(string role){
        var plan=roles[role];
        var heroes=builds.Where(h=>lessons[h.Id].Role==role).ToList();
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var head=Row(-1,82);head.Height=28;
        Add(head,Text(role,21,green,true),0);
        var count=Text("영웅 "+heroes.Count+"명",14,grey);
        count.HorizontalAlignment=HorizontalAlignment.Right;
        Add(head,count,1);body.Children.Add(head);
        var mission=Text(plan[0],17,white,true);
        mission.Height=33;body.Children.Add(mission);
        string[] phases={"라인전","중반","한타"};
        for(int i=0;i<phases.Length;i++){
            var row=Row(67,-1);row.Height=26;
            Add(row,Text(phases[i],15,i==2?gold:grey,true),0);
            Add(row,Text(plan[i+1],15,B("DBE6E4")),1);
            body.Children.Add(row);
        }
        var links=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var hero in heroes){
            var link=new Button{Content=hero.Korean,Tag=hero,Padding=new Thickness(7,4,7,4),
                Margin=new Thickness(0,0,5,0),FontSize=14,Background=B("233C3E"),Foreground=white,
                ToolTip=hero.Korean+"  ·  "+lessons[hero.Id].Specialty+"\n"+lessons[hero.Id].Overview};
            link.Click+=delegate{
                OpenBuilds();
                followHero=false;
                var query=Get<TextBox>("BuildQuery");
                query.Text=hero.Korean;
                if(displayHero!=hero)ShowHeroes(hero);
                query.SelectAll();
            };
            links.Children.Add(link);
        }
        body.Children.Add(new Viewbox{Height=34,Margin=new Thickness(0,9,0,0),HorizontalAlignment=HorizontalAlignment.Left,
            StretchDirection=StretchDirection.DownOnly,Child=links});
        return new Border{Tag=role,Margin=new Thickness(6),Padding=new Thickness(17,10,17,10),
            Background=B("102023"),BorderBrush=B("334D4B"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(11),Child=body};
    }
 }
}
