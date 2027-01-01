using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void LookUpCounter(ShopItem item){
        Btn("ShopGoal").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var query=Get<TextBox>("ShopQuery");
        query.Text=item.Name;query.SelectAll();query.Focus();
    }
    static Viewbox SkillLabel(string value,int size,Brush color,bool bold=false){
        return new Viewbox{Child=Text(value,size,color,bold),StretchDirection=StretchDirection.DownOnly,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
    }
    Button SkillRow(SkillAnswer a){
        var item=a.Item;
        var price=item.Price.ToString("N0");
        var budget=counterCash<0?"":counterCash<item.Price?"   ·   "+(item.Price-counterCash).ToString("N0")+" 영혼 부족":
            HasCash?"   ·   정가 구매 가능":"   ·   전환 직전 정가 충족";
        var button=CounterButton("",()=>LookUpCounter(item));
        button.Tag=a;button.Padding=new Thickness(0);button.Margin=new Thickness(0,2,0,0);
        button.Height=52;button.Background=B("192C30");button.BorderBrush=rule;
        button.ToolTip=LaneName(a.Hero)+"   "+a.Title+"  →  "+item.Name+"   ·   "+a.Method+
            "\n"+a.Timing+"\n정가 "+price+" 영혼"+budget+"\n구매 목표에서 찾기";
        var body=new StackPanel{Width=380};
        var line=Row(-1,23,128,51);line.Height=23;
        Add(line,SkillLabel(a.Title,16,white,true),0);
        Add(line,Text("→",16,grey),1);
        Add(line,SkillLabel(item.Name,16,green,true),2);
        var cost=Text(price,14,counterCash>=item.Price?green:gold,true);
        cost.HorizontalAlignment=HorizontalAlignment.Right;Add(line,cost,3);
        body.Children.Add(line);
        var timing=SkillLabel(a.Timing,14,grey);timing.Height=21;
        body.Children.Add(timing);button.Content=body;
        return button;
    }
    Border SkillCard(int hero){
        bool pinned=hero==priorityEnemy;
        var body=new StackPanel();
        var header=Row(-1,92);header.Height=30;
        var title=LaneName(hero)+(LaneEnemy(hero)?"    ·    라인 상대":"");
        Add(header,Text(title,17,pinned?gold:white,true),0);
        var pin=CounterButton(pinned?"우선 해제":"우선 표시",()=>TogglePriority(hero));
        pin.Padding=new Thickness(0);pin.Height=26;pin.Margin=new Thickness(0);pin.FontSize=14;
        pin.ToolTip="카운터 창과 Tab 안내에서 가장 먼저 보여요.";
        CounterSelected(pin,pinned);Add(header,pin,1);body.Children.Add(header);
        foreach(var a in skillBook[hero])body.Children.Add(SkillRow(a));
        return new Border{Tag=hero,Width=414,Height=149,Margin=new Thickness(3),Padding=new Thickness(8,4,8,4),
            Background=B("101F22"),BorderBrush=pinned?gold:rule,BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10),Child=body};
    }
    void ShowSkillCounters(){
        var shared=SharedCounter();
        counterHead.Text="적팀 주요 스킬     ·     "+(shared==""?"아이템을 눌러 구매 목표에서 찾기":shared);
        foreach(int hero in SkillOrder())counterResults.Children.Add(SkillCard(hero));
    }

    // On a 16:9 HUD the strip fits between the scoreboard and the left edge.
    // Narrow screens get only two priority cards below the scoreboard.
    const int SkillRailWidth=304,SkillRailRow=78,SkillRailHeader=34;
    Border CounterSummary(int hero){
        bool pinned=hero==priorityEnemy;
        var body=new StackPanel();
        var header=Row(-1,79);header.Height=24;
        Add(header,SkillLabel(LaneName(hero),16,pinned?gold:white,true),0);
        var status=Text(pinned?"우선":LaneEnemy(hero)?"라인 상대":"",13,pinned?gold:grey);
        status.HorizontalAlignment=HorizontalAlignment.Right;Add(header,status,1);
        body.Children.Add(header);
        foreach(var a in skillBook[hero]){
            var row=Row(-1,18,114);row.Height=23;
            Add(row,SkillLabel(a.Title,15,grey),0);
            Add(row,Text("→",14,grey),1);
            Add(row,SkillLabel(a.Item.Name,15,green,true),2);
            body.Children.Add(row);
        }
        return new Border{Background=B("F4122226"),BorderBrush=pinned?gold:B("405658"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),Child=body,
            Width=SkillRailWidth,Height=SkillRailRow-2,Padding=new Thickness(10,2,10,2),Margin=new Thickness(0,1,0,1)};
    }
    FrameworkElement SkillRail(int[] ids,bool narrow){
        var panel=new StackPanel{Orientation=narrow?Orientation.Horizontal:Orientation.Vertical};
        TextBlock.SetFontFamily(panel,win.FontFamily);
        if(!narrow){
            var line=SharedCounter();
            panel.Children.Add(new Border{Width=SkillRailWidth,Height=SkillRailHeader,Background=B("F41D3735"),
                CornerRadius=new CornerRadius(7),Padding=new Thickness(10,2,10,2),
                Child=SkillLabel(line==""?"스킬별 대응":line,15,gold,true)});
        }
        foreach(int hero in ids.Take(narrow?2:6))panel.Children.Add(CounterSummary(hero));
        return panel;
    }
    static Rect? SkillDock(D.Rectangle client,int count){
        if(client.Width<client.Height*1.76)return null;
        double scale=client.Height/1080.0;
        return new Rect(client.Left+12*scale,client.Top+80*scale,
            SkillRailWidth*scale,(SkillRailHeader+count*SkillRailRow)*scale);
    }
    void DisplaySkillCounters(D.Rectangle client){
        var dock=SkillDock(client,counterEnemies.Count);
        bool narrow=!dock.HasValue;
        string key="skill-counter/"+narrow+"/"+priorityEnemy+"/"+LaneId(2)+"/"+LaneId(3)+"/"+String.Join(",",counterEnemies);
        ShowDraftLayer(client,key,SkillRailWidth*Math.Min(2,counterEnemies.Count),SkillRailRow,
            ()=>SkillRail(SkillOrder().ToArray(),narrow),dock:dock);
    }
 }
}
