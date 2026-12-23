using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml;

namespace LaneCoach {
 sealed class KoPatch {
    const string Root="https://store.steampowered.com/news/app/1422450/view/";
    const string Feed="https://store.steampowered.com/feeds/news/app/1422450/?l=koreana";
    const int Limit=1024*1024;
    public string Id,Title,Group,Advice="",Body="",Original="";
    public DateTime Published;
    public string[] Changes=new string[0];
    public string Link{get{return Root+Id+"?l=koreana";}}
    public string Date{get{return Published.ToString("yyyy.MM.dd",CultureInfo.InvariantCulture);}}
    public bool SummaryMatches(string key){
        return (Title+" "+Group+" "+Date+" "+Advice+" "+string.Join(" ",Changes)).IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0;
    }
    public bool Matches(string key){
        return SummaryMatches(key)||(Original+" "+Body).IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0;
    }
    static bool Valid(string id){return Regex.IsMatch(id,@"\A[0-9]{10,20}\z");}
    static string Clean(string html){
        string lines=Regex.Replace(html,@"<\s*(?:br|/p|/li|/h[1-6]|/div)\b[^>]{0,1000}>","\n",RegexOptions.IgnoreCase);
        lines=WebUtility.HtmlDecode(Regex.Replace(lines,"<[^>]{0,2048}>",""));
        return Regex.Replace(Regex.Replace(lines,@"[^\S\n]+"," "),@" *\n[\n ]*","\n").Trim();
    }
    public static List<KoPatch> Read(string embedded,byte[] xml){
        var rows=new Dictionary<string,KoPatch>();
        foreach(var line in embedded.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            string[] p=line.Split('\t');
            if(p.Length<6||!Valid(p[0]))throw new InvalidDataException();
            rows.Add(p[0],new KoPatch{Id=p[0],Published=DateTime.ParseExact(p[1],"yyyy-MM-dd",CultureInfo.InvariantCulture),
                Group=p[2],Title=p[3],Advice=p[4],Changes=p.Skip(5).ToArray()});
        }
        if(xml!=null){
            if(xml.Length>Limit)throw new InvalidDataException();
            var doc=new XmlDocument{XmlResolver=null};
            var safe=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=Limit};
            using(var input=new MemoryStream(xml))
            using(var reader=XmlReader.Create(input,safe))doc.Load(reader);
            var seen=new HashSet<string>();
            foreach(XmlNode entry in doc.SelectNodes("/rss/channel/item")){
                if(seen.Count==20)break;
                if(entry["link"]==null||entry["title"]==null||entry["description"]==null||entry["pubDate"]==null)continue;
                string link=entry["link"].InnerText.Trim();
                if(!link.StartsWith(Root,StringComparison.Ordinal))continue;
                string id=link.Substring(Root.Length);
                DateTimeOffset stamp;
                if(!Valid(id)||!DateTimeOffset.TryParse(entry["pubDate"].InnerText,CultureInfo.InvariantCulture,DateTimeStyles.AllowWhiteSpaces,out stamp))continue;
                string title=Clean(entry["title"].InnerText),body=Clean(entry["description"].InnerText);
                if(title.Length==0||title.Length>250||body.Length==0||body.Length>130000||!seen.Add(id))continue;
                bool korean=Regex.IsMatch(body,"[가-힣]{2}");
                KoPatch note;
                if(!rows.TryGetValue(id,out note)){
                    note=new KoPatch{Id=id,Title=title,Group=korean?"Steam 한국어":"한국어 미공개"};
                    rows.Add(id,note);
                }
                note.Original=title;
                note.Published=stamp.UtcDateTime.AddHours(9);
                if(korean)note.Body=body;
            }
            if(seen.Count==0)throw new InvalidDataException();
        }
        return rows.Values.OrderByDescending(x=>x.Published).ToList();
    }
    public static byte[] Download(){
        ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072;
        var req=(HttpWebRequest)WebRequest.Create(Feed);
        req.UserAgent="DeadlockCoach/"+typeof(KoPatch).Assembly.GetName().Version;
        req.AllowAutoRedirect=false;
        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        req.Timeout=10000;req.ReadWriteTimeout=8000;
        using(var response=(HttpWebResponse)req.GetResponse())
        using(var s=response.GetResponseStream())
        using(var m=new MemoryStream()){
            if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>Limit)throw new InvalidDataException();
            var timer=Stopwatch.StartNew();
            byte[] data=new byte[16384];int n;
            while((n=s.Read(data,0,data.Length))>0){
                if(m.Length+n>Limit||timer.ElapsedMilliseconds>20000)throw new InvalidDataException();
                m.Write(data,0,n);
            }
            return m.ToArray();
        }
    }
    public static byte[] Cache(string path){
        var info=new FileInfo(path);
        return info.Exists&&info.Length<=Limit?File.ReadAllBytes(path):null;
    }
 }

 partial class Coach {
    List<KoPatch> notes;
    KoPatch patch;
    TextBox patchQuery;
    TextBlock patchStatus;
    StackPanel patchList,patchText;
    ScrollViewer patchScroll,patchArticle;
    Button patchRefresh;
    bool patchFull;
#if !TEST
    DateTime patchChecked=DateTime.MinValue,patchTried=DateTime.MinValue;
    string PatchPath{get{return Path.Combine(profileFolder,"steam-ko-v1.xml");}}
#endif
    static Button NewsButton(string title,Action run){
        var b=new Button{Content=title,Background=B("253D3E"),Foreground=green,Padding=new Thickness(14,8,14,8)};
        b.Click+=delegate{run();};
        return b;
    }
    static TextBlock NewsLine(string value,int size,Brush color,bool bold=false){
        var t=Text(value,size,color,bold);
        t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,3,0,5);t.LineHeight=size+8;
        return t;
    }
    void InitPatchNotes(){
        notes=KoPatch.Read(ResourceText("patches.tsv"),null);
        var pane=Get<StackPanel>("PatchPane");
        var bar=Row(85,310,80,-1,118);
        bar.Height=44;bar.Margin=new Thickness(0,14,0,16);
        Add(bar,Text("내용 검색",16,grey,true),0);
        patchQuery=new TextBox{Style=(Style)win.FindResource("Field"),MaxLength=50,FontSize=16,ToolTip="제목, 영웅 이름, 아이템 또는 날짜 검색"};
        Add(bar,patchQuery,1);
        var clear=NewsButton("전체",delegate{patchQuery.Clear();patchQuery.Focus();});
        clear.Margin=new Thickness(8,0,0,0);Add(bar,clear,2);
        patchStatus=Text("내장 한국어 요약",14,grey);
        patchStatus.Margin=new Thickness(16,0,8,0);
        patchStatus.TextTrimming=TextTrimming.CharacterEllipsis;
        Add(bar,patchStatus,3);
        patchRefresh=NewsButton("새로 고침",()=>RefreshPatches(true));
        Add(bar,patchRefresh,4);pane.Children.Add(bar);
        var grid=Row(314,16,-1);
        grid.Height=602;
        patchList=new StackPanel();
        patchScroll=new ScrollViewer{Content=patchList,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        Add(grid,patchScroll,0);
        patchText=new StackPanel();
        patchArticle=new ScrollViewer{Content=patchText,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        Add(grid,new Border{Background=B("101E21"),CornerRadius=new CornerRadius(12),Padding=new Thickness(22,17,16,16),Child=patchArticle},2);
        pane.Children.Add(grid);
        var caption=NewsLine("Steam 게시일은 한국 시간 기준이며 공지 제목의 날짜와 다를 수 있어요.  ·  새 공지는 창을 열 때 6시간 간격으로 확인해요.",14,grey);
        caption.Margin=new Thickness(0,14,0,0);pane.Children.Add(caption);
        Bind("PatchBtn",OpenPatches);
        patchQuery.TextChanged+=delegate{patchFull=false;patchScroll.ScrollToTop();ShowPatches();};
    }
    void OpenPatches(){
        Modal("PatchPane","한글 패치 노트");
#if !TEST
        if(patchChecked==DateTime.MinValue)try{
            byte[] cached=KoPatch.Cache(PatchPath);
            if(cached!=null){
                notes=KoPatch.Read(ResourceText("patches.tsv"),cached);
                patchChecked=File.GetLastWriteTimeUtc(PatchPath);
                patchStatus.Text="저장된 자료  ·  "+patchChecked.AddHours(9).ToString("MM.dd HH:mm")+" KST";
            }
        }catch(Exception){}
#endif
        patch=null;patchFull=false;
        patchQuery.Clear();patchScroll.ScrollToTop();ShowPatches();
        RefreshPatches(false);
    }
    void RefreshPatches(bool manual){
#if !TEST
        var now=DateTime.UtcNow;
        if(!patchRefresh.IsEnabled||(!manual&&patchChecked<=now&&(now-patchChecked).TotalHours<6))return;
        if((now-patchTried).TotalSeconds<(manual?60:600)){
            if(manual)patchStatus.Text="직전 확인 후 1분이 지나면 다시 확인할 수 있어요.";
            return;
        }
        patchTried=now;patchRefresh.IsEnabled=false;patchStatus.Text="Steam 공식 공지 확인 중…";
        string path=PatchPath;
        Task.Run(delegate{
            List<KoPatch> loaded=null;
            string status="연결 실패  ·  이전 자료 표시 중";
            try{
                var xml=KoPatch.Download();
                loaded=KoPatch.Read(ResourceText("patches.tsv"),xml);
                string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                status="Steam 확인  ·  "+now.AddHours(9).ToString("MM.dd HH:mm")+" KST";
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(tmp,xml);
                    if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
                }catch(Exception){status+="  ·  저장 실패";}
                finally{try{File.Delete(tmp);}catch(Exception){}}
            }catch(Exception){}
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                if(closing)return;
                patchStatus.Text=status;patchRefresh.IsEnabled=true;
                if(loaded==null)return;
                patchChecked=now;
                bool follow=patch==null||patch==notes.First()&&!patchFull&&patchArticle.VerticalOffset==0;
                notes=loaded;
                if(follow)patch=null;
                ShowPatches();
            }));
        });
#endif
    }
    void ShowPatches(){
        string key=patchQuery.Text.Trim();
        var results=notes.Where(x=>x.Matches(key)).ToList();
        string current=patch==null?"":patch.Id;
        patch=results.FirstOrDefault(x=>x.Id==current)??results.FirstOrDefault();
        patchList.Children.Clear();
        foreach(var item in results){
            bool on=item==patch;
            var labels=new StackPanel{Width=264};
            labels.Children.Add(Text(item.Date+"    ·    "+item.Group,14,on?green:grey));
            var title=Text(item.Title,16,B("F1F4ED"),true);
            title.Margin=new Thickness(0,5,0,0);title.TextTrimming=TextTrimming.CharacterEllipsis;
            labels.Children.Add(title);
            var b=new Button{Content=labels,Height=77,Margin=new Thickness(0,0,4,7),Padding=new Thickness(4),
                Background=B(on?"21483F":"1E3437"),BorderBrush=on?green:rule,ToolTip=item.Original==""?item.Title:item.Original};
            b.Click+=delegate{patch=item;patchFull=false;ShowPatches();};
            patchList.Children.Add(b);
        }
        if(patch!=null&&!patch.SummaryMatches(key))patchFull=true;
        ShowPatchText();
    }
    void ShowPatchText(){
        patchText.Children.Clear();patchArticle.ScrollToTop();
        if(patch==null){
            patchText.Children.Add(NewsLine("검색 결과가 없어요. 영웅 이름이나 날짜를 바꿔 보세요.",18,grey));
            return;
        }
        var top=Row(-1,143,154);top.Height=42;
        Add(top,Text(patch.Date+"    ·    "+patch.Group,15,green,true),0);
        bool summary=patch.Changes.Length>0,hasText=patch.Body.Length>0;
        bool full=hasText&&(!summary||patchFull);
        if(summary&&hasText)Add(top,NewsButton(full?"코치 요약":"공식 한국어",delegate{patchFull=!full;ShowPatchText();}),1);
        var open=NewsButton("Steam 원문 ↗",delegate{
            try{Process.Start(new ProcessStartInfo(patch.Link){UseShellExecute=true});}
            catch(System.ComponentModel.Win32Exception){patchStatus.Text="기본 브라우저를 열 수 없어요.";}
        });
        open.Margin=new Thickness(8,0,0,0);open.Foreground=gold;open.ToolTip=patch.Link;
        Add(top,open,2);patchText.Children.Add(top);
        var title=NewsLine(full?patch.Original:patch.Title,24,B("F5F0E5"),true);
        title.Margin=new Thickness(0,14,0,8);patchText.Children.Add(title);
        if(full){
            string key=patchQuery.Text.Trim();
            bool filter=key!=""&&patch.Body.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0;
            patchText.Children.Add(NewsLine(filter?"Steam 공식 한국어  ·  검색어를 포함한 문단":"Steam 공식 한국어",15,green,true));
            var body=patch.Body.Split('\n').Where(x=>!filter||x.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0);
            patchText.Children.Add(NewsLine(string.Join("\n\n",body),16,B("D7E4E2")));
        }else if(summary){
            var tip=new StackPanel();tip.Children.Add(Text("코치의 한마디",15,gold,true));
            tip.Children.Add(NewsLine(patch.Advice,17,B("F3F1E7")));
            patchText.Children.Add(new Border{Background=B("243634"),CornerRadius=new CornerRadius(9),Padding=new Thickness(15,12,15,7),
                Margin=new Thickness(0,4,0,10),Child=tip});
            foreach(string entry in patch.Changes){
                var pair=entry.Split('|');
                patchText.Children.Add(NewsLine(pair[0],17,green,true));
                patchText.Children.Add(NewsLine(pair[1],16,B("CFDFDD")));
            }
            patchText.Children.Add(NewsLine("코치 한국어 요약  ·  전체 공지는 Steam 원문에서 확인하세요.",14,grey));
        }else patchText.Children.Add(NewsLine("Steam에서 아직 한국어 본문을 제공하지 않아요. 위의 원문 버튼으로 공지를 읽을 수 있어요.",17,grey));
    }
 }
}
