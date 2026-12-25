using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    readonly Border[] ultCards=new Border[6];
    readonly TextBlock[] ultNames=new TextBlock[6],ultLabels=new TextBlock[6],ultShort=new TextBlock[6];
    readonly Viewbox[] ultBoxes=new Viewbox[6];
    Border ultStrip;
    UniformGrid ultGrid;
    static readonly Brush ultBg=B("192B2D"),ultFocus=B("352E2B");
    static Brush UltimateColor(string status){
        return status=="미확인"?grey:status.StartsWith("준비")?foeBrush:green;
    }
    void InitUltimatePanel(){
        var panel=Get<UniformGrid>("EnemyUlts");
        for(int i=0;i<6;i++){
            var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            ultNames[i]=Text("",14,white,true);
            ultLabels[i]=Text("",15,grey,true);
            foreach(var t in new[]{ultNames[i],ultLabels[i]})
                lines.Children.Add(new Viewbox{Height=21,StretchDirection=StretchDirection.DownOnly,Child=t});
            var card=ultCards[i]=new Border{Child=lines,CornerRadius=new CornerRadius(7),
                BorderThickness=new Thickness(1),Margin=new Thickness(3,0,3,0),Padding=new Thickness(3,1,3,1)};
            panel.Children.Add(card);
        }
    }
    bool LaneEnemy(int id){return id!=0&&(id==LaneId(2)||id==LaneId(3));}
    void PaintUltimates(int s){
        bool enabled=ScanEnabled;
        Btn("LaneScan").Content=enabled?"상단 인식 켬":"상단 인식 끔";
        Btn("LaneScan").Foreground=enabled?green:grey;
        Btn("UltMode").Content="게임 위 · "+(ultMode==0?"자동":ultMode==1?"전체":"끔");
        Txt("UltHint").Text=!enabled?"상단 인식을 켜면 상대의 궁극기를 확인해요.":
            !foreground||!ClockMoving?"게임 화면과 시계가 보이면 확인해요.":
            "남은 시간은 추정치예요.  * 별도 조건  ·  마우스를 올려 자세히 보기";
        double now=Now;
        for(int i=0;i<6;i++){
            int id=enabled?topRoster.Enemy(i):0;
            bool focus=LaneEnemy(id);
            string name=id==0?"상대 "+(i+1):LaneName(id);
            string label=id!=0&&ClockMoving&&foreground?ultimates.Label(id,s,now):"미확인";
            ultNames[i].Text=name;ultNames[i].Foreground=id==0?grey:white;
            ultLabels[i].Text=label;ultLabels[i].Foreground=UltimateColor(label);
            var card=ultCards[i];
            card.Background=focus?ultFocus:ultBg;card.BorderBrush=focus?foeBrush:rule;
            string hint=id==0?"초상화와 궁극기 표시가 선명할 때 확인해요.":
                name+"  ·  "+lessons[id].Names[3]+(focus?"  ·  라인 상대":"")+"\n"+ultimates.Detail(id,s,now);
            if((string)card.ToolTip!=hint)card.ToolTip=hint;
        }
    }
    void CreateUltimateStrip(){
        var row=Row(30,-1);row.Width=382;
        var title=Text("궁",15,gold,true);title.HorizontalAlignment=HorizontalAlignment.Center;
        Add(row,title,0);
        ultGrid=new UniformGrid();
        for(int i=0;i<6;i++){
            ultShort[i]=Text("",15,white,true);
            ultBoxes[i]=new Viewbox{Height=22,Margin=new Thickness(3,0,3,0),
                StretchDirection=StretchDirection.DownOnly,Child=ultShort[i]};
            ultGrid.Children.Add(ultBoxes[i]);
        }
        Add(row,ultGrid,1);
        ultStrip=new Border{CornerRadius=new CornerRadius(8),Background=B("F0102023"),
            Visibility=Visibility.Collapsed,Child=new Viewbox{Child=row}};
        overlayStage.Children.Add(ultStrip);
    }
    void PositionUltimateStrip(OverlayLayout layout,int s,ref D.Rectangle bounds){
        if(s<0||!OverlayEnabled||!ScanEnabled||!foreground||!ClockMoving||ultMode==2||
           tabHeld||showingRisk||Respawning||returning>=0||LowHealth||Now<peekUntil){
            ultStrip.Visibility=Visibility.Collapsed;return;
        }
        bool all=ultMode==1||s>=480;
        int n=0;bool any=false;
        double now=Now;
        for(int i=0;i<6;i++){
            int id=topRoster.Enemy(i);
            if(!all&&!LaneEnemy(id))continue;
            string label=ultimates.Label(id,s,now);
            if(label!="미확인")any=true;
            var t=ultShort[n++];
            t.Text=(id==0?"상대 "+(i+1):LaneName(id))+"  "+label.Replace("쿨 약 ","약 ");
            t.Foreground=UltimateColor(label);
        }
        if(!any){ultStrip.Visibility=Visibility.Collapsed;return;}
        for(int i=0;i<6;i++)ultBoxes[i].Visibility=i<n?Visibility.Visible:Visibility.Collapsed;
        ultGrid.Columns=all?3:n;ultGrid.Rows=all?2:1;
        int height=(int)Math.Round(layout.Card.Width*(all?50.0:28.0)/392);
        var box=new D.Rectangle(layout.Card.Left,bounds.Top-height-4,layout.Card.Width,height);
        bounds=D.Rectangle.Union(bounds,box);
        PositionPart(ultStrip,box,bounds);
        ultStrip.Opacity=mapSettings[2]/100.0;
        ultStrip.Visibility=Visibility.Visible;
    }
 }
}
