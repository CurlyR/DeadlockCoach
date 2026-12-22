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
    BuildHero pickedHero;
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
        Bind("FirstMatch",FirstMatch);
        Bind("Builds",OpenBuilds);
        Bind("ClearBuild",delegate{
            var box=Get<TextBox>("BuildQuery");box.Clear();box.Focus();
        });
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
        followHero=true;panelHeroId=heroSignal.Id;
        ShowHeroes(CurrentHero??pickedHero);
        box.Focus();
    }
    void ShowHeroes(BuildHero picked) {
        var query=Get<TextBox>("BuildQuery").Text;
        Txt("BuildHint").Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;
        string key=BuildHero.Normalize(query);
        var list=builds.Where(x=>x.Matches(key)).ToList();
        var active=list.Count==1?list[0]:list.Contains(picked)?picked:null;
        if(active!=null&&active!=CurrentHero)pickedHero=active;
        var grid=Get<WrapPanel>("BuildHeroes");grid.Children.Clear();
        Txt("BuildCount").Text=key==""?"영웅 "+builds.Count+"명   ·   빌드 "+builds.Sum(h=>h.Choices.Length)+"개":"검색 결과  "+list.Count+"명";
        foreach(var h in list) {
            bool on=h==active;
            var tile=new StackPanel();
            tile.Children.Add(Text(h.Korean,h.Korean.Length>6?13:15,on?green:B("ECEFE9"),true));
            var id=Text(h.Featured(key).Id,14,on?green:grey);
            id.HorizontalAlignment=HorizontalAlignment.Center;
            tile.Children.Add(id);
            var b=new Button{Content=tile,Width=106,Height=48,Padding=new Thickness(1),Margin=new Thickness(3),
                Background=B(on?"244E43":"203438"),BorderBrush=B(on?"7BD6B0":"2D4446"),
                ToolTip=h.English+"  ·  빌드 "+h.Choices.Length+"개 보기"};
            b.Click+=delegate{followHero=false;ShowHeroes(h);};
            grid.Children.Add(b);
        }
        var options=Get<WrapPanel>("BuildOptions");options.Children.Clear();
        if(active==null) {
            Txt("BuildName").Text=list.Count==0?"일치하는 영웅이 없어요":"플레이할 영웅을 골라주세요";
            Txt("BuildResult").Text=list.Count==0?"이름 일부나 초성으로 다시 찾거나 ‘전체’를 누르세요.":
                autoHero&&hudOn?"게임 하단에 스킬이 보이면 자동으로 찾아요. 영웅을 직접 선택해도 돼요.":
                "영웅을 누르면 원문 순서대로 빌드 번호가 나와요.";
            return;
        }
        Txt("BuildName").Text=active.Korean+"   ·   "+active.English+(active==CurrentHero?"     자동 인식":"");
        Txt("BuildResult").Text="번호를 누르면 숫자만 복사하고 이 창을 닫아요. 구매 예약은 그대로 유지돼요.";
        var featured=active.Featured(key);
        foreach(var item in active.Choices.OrderByDescending(x=>x==featured)){
            var card=new StackPanel();
            var line=Row(118,57);
            var code=Text(item.Id,23,green,true);code.FontFamily=new FontFamily("Bahnschrift");
            Add(line,code,0);Add(line,Text("복사",14,green,true),1);
            card.Children.Add(line);
            card.Children.Add(Text(item.Author,14,grey));
            if(item.Style!="")card.Children.Add(Text(item.Style,14,gold,true));
            var b=new Button{Width=208,Height=92,Margin=new Thickness(3),Padding=new Thickness(4),
                Background=B("203B36"),BorderBrush=B("416859"),Content=card,ToolTip=active.Korean+" "+item.Id+" 복사"};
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
