using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 partial class Coach {
    FrameworkElement InvestmentCard(int category,int tier){
        string title=category==0?"무기 투자":category==1?"마법 투자":"생명 투자";
        string stat=category==0?"피해":category==1?"마력":"체력";
        Brush accent=category==0?gold:category==1?B("DFBAFF"):B("B3EB83");
        Brush dark=B("101411"),stripe=B("181C19"),muted=B("BEBCB2");
        bool estimated=tier>=1&&tier<=InvestmentTable.Costs.Length;
        var body=new StackPanel();
        var head=Row(-1,44);head.Height=27;
        Add(head,Text(title,16,accent,true),0);
        var stage=Text(estimated?tier+"단계":"기준표",12,estimated?accent:muted,true);
        stage.TextAlignment=TextAlignment.Right;
        Add(head,stage,1);
        body.Children.Add(head);
        var note=Text(estimated?"게이지로 추정한 단계":"구간별 누적 보너스",12,muted);
        note.Height=18;body.Children.Add(note);
        var labels=Row(60,-1);labels.Height=24;
        var costLabel=Text("영혼",12,muted,true);
        var bonusLabel=Text("누적 "+stat,12,muted,true);
        costLabel.TextAlignment=TextAlignment.Right;
        Add(labels,costLabel,0);
        Add(labels,new Viewbox{Child=bonusLabel,StretchDirection=StretchDirection.DownOnly,
            HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,4,0)},1);
        body.Children.Add(labels);

        // Read from the bottom up, in the direction of the adjacent gauge.
        for(int i=InvestmentTable.Costs.Length;i>0;i--){
            int cost=InvestmentTable.Costs[i-1];
            bool selected=i==tier;
            var row=Row(14,46,-1);row.Height=23;
            row.Background=selected?accent:i%2==1?stripe:dark;
            if(cost==4800)Add(row,Text("★",11,selected?dark:gold),0);
            var souls=Text(cost.ToString("N0",CultureInfo.InvariantCulture),14,selected?dark:white,selected);
            string value="+"+InvestmentTable.Bonus(category,i)+(category==1?"":"%");
            var bonus=Text(value,14,selected?dark:accent,true);
            souls.TextAlignment=bonus.TextAlignment=TextAlignment.Right;
            bonus.Margin=new Thickness(0,0,4,0);
            Add(row,souls,1);Add(row,bonus,2);
            body.Children.Add(row);
        }
        return new Border{Width=142,Height=331,Padding=new Thickness(5,0,5,0),Background=dark,
            CornerRadius=new CornerRadius(5),Child=body,IsHitTestVisible=false};
    }
 }
}
