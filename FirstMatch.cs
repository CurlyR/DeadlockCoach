using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 partial class Coach {
    void FirstMatch() {
        Modal("FirstPane","첫 판 길잡이");
        var list=Get<StackPanel>("FirstPane");
        if(list.Children.Count>0)return;
        var intro=Text("처음엔 병사를 챙기고 살아 돌아오는 것부터 연습해요.",17,green,true);
        intro.Margin=new Thickness(0,0,0,15);
        list.Children.Add(intro);
        Step(list,"01","본진에서 출발","출발 전에는 라인을 바꿀 수 있어요. 짚라인을 올려다보고 점프해요.",
             "적이 보이면 아군 쪽에서 미리 내려요. 기본 하차 키는 Ctrl이에요.");
        Step(list,"02","첫 병사 무리","우리 가디언으로 빠질 수 있는 모퉁이에서 체력이 낮은 적 병사를 쏴요.",
             "뜬 구슬은 쏘고 바닥 구슬은 안전할 때만 가까이 가서 챙겨요.");
        Step(list,"03","체력이 낮을 때","벽 뒤로 빠져요. 적 깃발병을 잡으면 바닥에 회복 팩이 떨어져요.",
             "상대가 지키고 있으면 팩을 포기하고 아군 쪽으로 물러나요.");
        Step(list,"04","첫 아이템 사기","우리 가디언 옆 상점의 노란 칸 안에서 빌드의 첫 아이템을 사요.",
             "우리 가디언이 무너졌다면 이 상점은 닫혀요. 본진에서 사세요.");
        Step(list,"05","적 가디언 앞","아군 병사를 먼저 보내고 적 가디언 머리의 화로를 조준해요.",
             "레이저가 나를 향하면 바로 벽 뒤로 빠져요.");
        Step(list,"06","옆 라인 돕기","내 라인의 병사를 밀고, 옆 라인에 합류할 아군이 보일 때만 가요.",
             "우리 가디언이 무너지면 아군 워커 앞에서 밀려오는 병사를 잡아요.");
        Step(list,"07","워커 공격","아군 병사와 함께 두 흰 원 사이에 서서 쏴요. 작은 원 안은 위험해요.",
             "초록 하트가 보이면 적 병사를 정리하고 아군 병사를 데려와요.");
        Step(list,"08","적 기지 진입","한 입구의 가디언 둘을 부수고 두 성소를 각각 발판 위에서 쏴요.",
             "패트론을 쓰러뜨린 뒤 약해진 패트론은 구덩이 안에서 공격해요.");
    }
    static void Step(StackPanel list,string number,string label,string action,string caution) {
        var row=Row(39,145,-1);
        Add(row,Text(number,16,green,true),0);
        Add(row,Text(label,17,B("FBF3E2"),true),1);
        var body=new StackPanel();
        foreach(string line in new[]{action,caution}){
            var part=Text(line,15,line==action?B("ECF2EF"):grey);
            part.TextWrapping=TextWrapping.Wrap;part.LineHeight=22;
            body.Children.Add(part);
        }
        Add(row,body,2);
        list.Children.Add(new Border{Child=row,BorderBrush=B("354649"),BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(0,10,0,10)});
    }
 }
}
