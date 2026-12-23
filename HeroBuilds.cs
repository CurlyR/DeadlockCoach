using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LaneCoach {
 sealed class BuildChoice {
    public readonly string Id, Author, Style;
    public BuildChoice(string value) {
        string[] p=value.Split('|');
        if(p.Length!=4 || p[0].Length==0 || !p[0].All(c=>c>='0'&&c<='9'))
            throw new InvalidDataException("Invalid build entry");
        Id=p[0];Author=p[1]+(p[2]==""?"":" · "+p[2]);Style=p[3];
    }
 }

 sealed class BuildHero {
    public readonly int Id;
    public readonly string Korean,English;
    public readonly BuildChoice[] Choices;
    readonly string[] terms;
    const string Initials="ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    public static string Normalize(string s) {
        return new string(s.ToLowerInvariant().Where(c=>!Char.IsWhiteSpace(c)&&c!='&'&&c!='-').ToArray());
    }
    static char Initial(char c) {return c>='가'&&c<='힣'?Initials[(c-'가')/588]:c;}
    public BuildHero(string line) {
        var fields=line.Split('\t');
        Id=int.Parse(fields[0]);Korean=fields[1];English=fields[2];
        Choices=fields.Skip(4).Select(s=>new BuildChoice(s)).ToArray();
        var names=new[]{Korean,English}.Concat(fields[3].Split(' ')).Where(x=>x!="").Select(Normalize).ToArray();
        terms=names.Concat(names.Select(s=>new string(s.Select(Initial).ToArray()))).ToArray();
    }
    public bool Matches(string key) {
        return terms.Any(x=>x.Contains(key)) || Choices.Any(x=>x.Id.StartsWith(key,StringComparison.Ordinal));
    }
    public BuildChoice Featured(string key) {
        return Choices.FirstOrDefault(x=>x.Id.StartsWith(key,StringComparison.Ordinal))??Choices[0];
    }
 }

 partial class Coach {
    const string BuildPost="https://gall.dcinside.com/mgallery/board/view/?id=deadlock&no=150435";
    readonly List<BuildHero> builds=new List<BuildHero>();
    BuildHero pickedHero,displayHero;
    int buildSort;
    static readonly string[] SortNames={"가나다순","종합 티어","승률순","픽률순"};
    bool followHero;
    int panelHeroId;
    bool BrowsingBuilds{get{return Blocking&&Get<StackPanel>("BuildPane").Visibility==Visibility.Visible;}}
    double copiedUntil;
    void InitBuilds() {
        using(var input=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("builds.tsv"))){
            var date=input.ReadLine().Substring(2).Replace("-",".");
            Txt("BuildDate").Text="데드락 갤러리  ·  "+date+" 원문 순서  ·  삭제된 빌드는 검색되지 않을 수 있어요";
            while(!input.EndOfStream) builds.Add(new BuildHero(input.ReadLine()));
        }
        InitHeroGuide();
        Bind("FirstMatch",FirstMatch);
        Bind("Builds",OpenBuilds);
        Txt("BuildFormula").ToolTip=GradeHelp;
        Bind("BuildSort",delegate{
            buildSort=(buildSort+1)%SortNames.Length;
            Btn("BuildSort").Content="정렬  ·  "+SortNames[buildSort];
            ShowHeroes(displayHero);
        });
        Bind("ClearBuild",FullRoster);
        Bind("BuildSource",delegate{
            try{Process.Start(new ProcessStartInfo(BuildPost){UseShellExecute=true});}
            catch(System.ComponentModel.Win32Exception){Txt("BuildResult").Text="브라우저를 열 수 없어요. 데드락 갤러리 150435번 글을 확인하세요.";}
        });
        Get<TextBox>("BuildQuery").TextChanged+=delegate{followHero=false;ShowHeroes(null);};
    }
    void OpenBuilds() {
        Modal("BuildPane","영웅별 추천 빌드");
        var box=Get<TextBox>("BuildQuery");
        if(box.Text.Length!=0)box.Clear();
        followHero=true;panelHeroId=EffectiveHeroId;
        ShowHeroes(CurrentHero??pickedHero);
        box.Focus();
        RefreshStats(false);
    }
    static Border GradeBadge(Figure figure){
        var color=GradeBrush(figure);
        var label=Text(figure==null?"—":figure.Grade,figure==null||figure.Score<0?12:16,color,true);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        return new Border{Width=figure!=null&&figure.Score<0?38:26,Height=23,CornerRadius=new CornerRadius(5),
            Background=B("112125"),Child=label,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
    }
    void ShowHeroes(BuildHero picked) {
        var query=Get<TextBox>("BuildQuery").Text;
        Txt("BuildHint").Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;
        string key=BuildHero.Normalize(query);
        var list=builds.Where(x=>x.Matches(key)).ToList();
        if(buildSort!=0)list=list.OrderByDescending(h=>{
            var f=stats.Heroes[h.Id];
            return buildSort==1?f.Score:buildSort==2?f.Win:f.Share;
        }).ToList();
        var active=list.Count==1?list[0]:list.Contains(picked)?picked:null;
        displayHero=active;
        if(active!=null&&active!=CurrentHero)pickedHero=active;
        var grid=Get<WrapPanel>("BuildHeroes");grid.Children.Clear();
        Txt("BuildCount").Text=key==""?"영웅 "+builds.Count+"명   ·   빌드 "+builds.Sum(h=>h.Choices.Length)+"개":"검색 결과  "+list.Count+"명";
        foreach(var h in list) {
            bool on=h==active;
            var f=stats.Heroes[h.Id];
            var tile=new StackPanel{Width=150};
            var title=Row(120,30);
            Add(title,Text(h.Korean,h.Korean.Length>6?15:16,on?green:B("F4F2E9"),true),0);
            Add(title,GradeBadge(f),1);
            tile.Children.Add(title);
            tile.Children.Add(Text(h.Featured(key).Id,14,on?green:B("A2C5C4")));
            var rates=Row(77,73);
            Add(rates,Text("승률 "+f.Rate,14,green,true),0);
            Add(rates,Text("픽률 "+f.Pick,14,B("CADAD9")),1);
            tile.Children.Add(rates);
            var b=new Button{Content=tile,Width=168,Height=66,Padding=new Thickness(1),Margin=new Thickness(3),
                Background=B(on?"244E43":"203438"),BorderBrush=B(on?"7BD6B0":"2D4446"),
                ToolTip=h.English+"  ·  빌드 "+h.Choices.Length+"개 보기\n"+f.Tooltip+"\n영웅 픽률은 전체 "+StatsModeLabel+" 중 이 영웅이 등장한 비율이에요."};
            b.Click+=delegate{followHero=false;ShowHeroes(h);};
            grid.Children.Add(b);
        }
        ShowHeroGuide(active,list.IndexOf(active));
        var options=Get<WrapPanel>("BuildOptions");options.Children.Clear();
        if(active==null) {
            Txt("BuildName").Text=list.Count==0?"일치하는 영웅이 없어요":"플레이할 영웅을 골라주세요";
            Txt("BuildResult").Text=list.Count==0?"이름 일부나 초성으로 다시 찾거나 ‘전체’를 누르세요.":
                autoHero&&hudOn?"영웅을 누르면 스킬, 역할별 운영과 상대법을 볼 수 있어요. 게임에서 스킬이 보이면 자동으로 찾아요.":
                "영웅을 누르면 빌드 번호, 스킬, 역할별 운영과 상대법이 나와요.";
            return;
        }
        var hero=stats.Heroes[active.Id];
        Txt("BuildName").Text=active.Korean+"   ·   "+active.English+(active==CurrentHero?"     자동 인식":"")+
            "      "+hero.Grade+" 티어     승률 "+hero.Rate+"     픽률 "+hero.Pick+"     "+hero.Count.ToString("N0")+"경기";
        Txt("BuildResult").Text="빌드 픽률은 이 영웅의 시작 빌드가 확인된 경기 기준이에요.  번호를 누르면 숫자만 복사하고 창이 닫혀요.";
        var featured=active.Featured(key);
        foreach(var item in active.Choices.OrderByDescending(x=>x==featured)){
            var f=stats.Build(active.Id,item.Id);
            var card=new StackPanel{Width=416};
            var line=Row(125,226,65);
            var code=Text(item.Id,24,green,true);code.FontFamily=new FontFamily("Bahnschrift");
            Add(line,code,0);Add(line,Text("번호 복사",14,green,true),2);
            var tag=GradeBadge(f);tag.HorizontalAlignment=HorizontalAlignment.Left;
            Add(line,tag,1);card.Children.Add(line);
            var info=Text(item.Author+(item.Style==""?"":"     ·     "+item.Style),15,grey);
            info.Margin=new Thickness(0,2,0,5);card.Children.Add(info);
            card.Children.Add(Text(f==null?"집계된 경기 없음":
                "승률  "+f.Rate+"       픽률  "+f.Pick+"       "+f.Count.ToString("N0")+"경기",16,B("F4F2E9"),true));
            var b=new Button{Width=448,Height=98,Margin=new Thickness(3),Padding=new Thickness(4),
                Background=B("203B36"),BorderBrush=B("416859"),Content=card,ToolTip=active.Korean+" "+item.Id+" 복사"+
                (f==null?"":"\n"+f.Tooltip+"\n티어는 추천 빌드 전체에서 비교해요.")};
            b.Click+=delegate{CopyBuild(active,item,Clipboard.SetText);};
            options.Children.Add(b);
        }
    }
    void CopyBuild(BuildHero hero,BuildChoice item,Action<string> copy) {
        try {
            copy(item.Id);
            pickedHero=hero;
            Txt("BuildBadge").Text="복사 완료 · "+item.Id;
            copiedUntil=Now+8;
            ClosePanel();
        } catch(System.Runtime.InteropServices.ExternalException) {
            Txt("BuildResult").Text="클립보드를 사용할 수 없어요. 검색창에 "+item.Id+" 번호를 직접 입력하세요.";
        }
    }
 }
}
