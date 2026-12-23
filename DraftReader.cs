using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using Windows.Media.Ocr;

namespace LaneCoach {
 // A sample contains only normalized catalog IDs in left-to-right order.
 // The caller confirms a second independent sample before showing advice.
 internal sealed class DraftRead {
    public uint[] Ids;
    public bool[] Enhanced;
    public bool Brawl,Specific;
 }

 internal sealed class DraftReader {
    readonly CombatReader ocr=new CombatReader();
    internal sealed class Label {
        internal readonly double X,Y,H;
        internal readonly string Text;
        internal Label(string text,double x,double y,double height){
            Text=BuildHero.Normalize(text.Replace('’','\'').Trim().Trim('!','！',':','：','·'));
            X=x;Y=y;H=height;
        }
    }
    sealed class Candidate {
        public Label Title;
        public uint Id;
        public bool Enhanced;
    }
    // Windows can return the three headings as a single line. Split only
    // across a wide horizontal gap; never search arbitrary substrings.
    internal static IEnumerable<Label> Labels(OcrResult result,int width,int height){
        foreach(var line in result.Lines){
            var words=line.Words.OrderBy(w=>w.BoundingRect.X).ToArray();
            for(int i=0;i<words.Length;){
                int start=i++;
                var r=words[start].BoundingRect;
                double l=r.X,t=r.Y,b=r.Bottom,right=r.Right;
                while(i<words.Length){
                    var next=words[i].BoundingRect;
                    if(next.X-right>Math.Max(width*.014,Math.Max(next.Height,r.Height)*1.2))break;
                    t=Math.Min(t,next.Y);b=Math.Max(b,next.Bottom);right=Math.Max(right,next.Right);
                    i++;
                }
                string value=String.Join("",words.Skip(start).Take(i-start).Select(w=>w.Text));
                yield return new Label(value,(l+right)/2/width,(t+b)/2/height,(b-t)/height);
            }
        }
    }
    static readonly Regex DraftAnchor=new Regex(
        @"^(?:길거리난투|streetbrawl|다시굴리기횟수사용|남은리롤[:：]?\d+회|아이템건너뛰기|아이템선택|[1-9]중[1-9]선택|selectitems|choice[1-9]of[1-9]|userero(?:ll|ii)|\d+rero(?:ll|ii)s?remaining|skipitem|라운드시작까지|roundbeginsin)$");
    static readonly Regex ShopAnchor=new Regex(
        @"^(?:allitems|brows[e]?builds|builds|quickbuy|sellitems?|inventory|broker|thebroker|모든아이템|전체아이템|빌드탐색|빠른구매|아이템판매|보관함|브로커|암상인)$");
    static bool IsBoost(string s){return s=="enhanced"||s=="강화";}
    static Candidate Match(Label title,Dictionary<string,uint> names){
        uint id;
        string key=title.Text;
        if(names.TryGetValue(key,out id))return new Candidate{Id=id,Title=title};
        // Korean Windows OCR often reads the double L in Bullets as II.
        // Try this one glyph substitution only against a complete name.
        if(key.Contains("ii")&&names.TryGetValue(key.Replace("ii","ll"),out id))
            return new Candidate{Id=id,Title=title};
        // Exact names take precedence: 강화 탄창 is an ordinary item name.
        foreach(string prefix in new[]{"enhanced","강화"}){
            if(key.StartsWith(prefix,StringComparison.Ordinal)&&names.TryGetValue(key.Substring(prefix.Length),out id))
                return new Candidate{Id=id,Enhanced=true,Title=title};
            if(key.EndsWith(prefix,StringComparison.Ordinal)&&names.TryGetValue(key.Substring(0,key.Length-prefix.Length),out id))
                return new Candidate{Id=id,Enhanced=true,Title=title};
        }
        return null;
    }
    internal static DraftRead Parse(IEnumerable<Label> labels,Dictionary<string,uint> names){
        if(names==null||names.Count==0||labels==null)return null;
        var parts=labels.Where(l=>l.Text.Length>0&&l.H>=.010&&l.H<.18).Take(131).ToArray();
        if(parts.Length>130||parts.Any(l=>ShopAnchor.IsMatch(l.Text)))return null;
        bool brawl=parts.Any(l=>DraftAnchor.IsMatch(l.Text));
        var picks=new List<Candidate>();
        foreach(var p in parts){
            if(p.X<.035||p.X>.965||p.Y<.12||p.Y>.89||p.H<.015||p.H>.091)continue;
            var hit=Match(p,names);
            if(hit==null&&!IsBoost(p.Text)){
                // Support a wrapped long heading only when the second line
                // is immediately below, centred, and in the same font size.
                var line2=parts.Where(next=>next.Y>p.Y&&next.Y-p.Y<p.H*1.95&&
                    Math.Abs(p.X-next.X)<.037&&next.H>p.H*.62&&next.H<p.H*1.6&&!IsBoost(next.Text)).ToArray();
                uint id;
                if(line2.Length==1&&names.TryGetValue(p.Text+line2[0].Text,out id))
                    hit=new Candidate{Title=p,Id=id};
            }
            if(hit!=null&&hit.Id!=0)picks.Add(hit);
        }
        if(picks.Count<3||picks.Count>4||picks.Select(p=>p.Id).Distinct().Count()!=picks.Count)return null;
        var row=picks.OrderBy(p=>p.Title.X).ToArray();
        double step=(row.Last().Title.X-row.First().Title.X)/(row.Length-1);
        double center=(row.Last().Title.X+row.First().Title.X)*.5;
        // Reject inventory grids, sidebars, isolated tooltip words and a
        // partial row of four. All coordinates refer to the central crop.
        if(step<.12||step>.40||Math.Abs(center-.5)>Math.Min(.105,step*.43))return null;
        if(row.Max(p=>p.Title.H)>row.Min(p=>p.Title.H)*1.95||
           row.Max(p=>p.Title.Y)-row.Min(p=>p.Title.Y)>.11)return null;
        for(int i=1;i<row.Length;i++)
            if(Math.Abs(row[i].Title.X-row[i-1].Title.X-step)>step*.32)return null;
        foreach(var pick in row){
            var p=pick.Title;
            if(parts.Any(b=>IsBoost(b.Text)&&Math.Abs(b.X-p.X)<step*.36&&
                b.Y<p.Y+.07&&b.Y>p.Y-.30))pick.Enhanced=true;
        }
        return new DraftRead{Brawl=brawl,Specific=parts.Any(l=>DraftAnchor.IsMatch(l.Text)&&l.Text!="아이템선택"&&l.Text!="selectitems"),Ids=row.Select(p=>p.Id).ToArray(),
            Enhanced=row.Select(p=>p.Enhanced).ToArray()};
    }
    internal DraftRead Image(Bitmap crop,Dictionary<string,uint> names){
        if(crop==null||crop.Width<400||crop.Height<200)return null;
        int width=Math.Min(1480,Math.Max(1140,crop.Width));
        int height=(int)Math.Round(crop.Height*(double)width/crop.Width);
        using(var reduced=new Bitmap(crop,width,height)){
            var result=ocr.Recognize(reduced);
            return result==null?null:Parse(Labels(result,width,height),names);
        }
    }
 }
 static partial class GameClock {
    static readonly DraftReader draftOcr=new DraftReader();
    internal static DraftRead ReadDraft(Dictionary<string,uint> names){
        IntPtr old=IntPtr.Zero;
        try{
            IntPtr game=ForegroundGame();
            if(game==IntPtr.Zero)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point origin=new Point();
            if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref origin)||rc.R<rc.B||rc.B<720||rc.B>4320)return null;
            // Leave the top score strip, lower inventory and the coach's
            // own draft advice outside the OCR crop, also on ultrawide.
            int width=Math.Min((int)(rc.R*.94),(int)(rc.B*1.53));
            int top=(int)(rc.B*.16),height=(int)(rc.B*.84)-top;
            using(var crop=ReadPart(game,origin.X+(rc.R-width)/2,origin.Y+top,width,height)){
                if(GetForegroundWindow()!=game)return null;
                var result=draftOcr.Image(crop,names);
                return GetForegroundWindow()==game?result:null;
            }
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }
}
