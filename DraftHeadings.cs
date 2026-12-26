using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace LaneCoach {
 internal sealed partial class DraftReader {
    // The snowflake art and the dark outline can cause OCR to miss the
    // entire heading. Stack only the three title bands, preserving order.
    internal uint[] IsolatedTitles(Bitmap crop,Dictionary<string,uint> names,bool holiday,string[] texts=null,int enhanced=0){
        var ids=new uint[3];
        double scale=crop.Height/734.0;
        using(var bands=new Bitmap(380,246,PixelFormat.Format32bppRgb)){
            using(var g=Graphics.FromImage(bands)){
                g.Clear(Color.Black);
                for(int i=0;i<3;i++){
                    double x=crop.Width*.5+(i-1)*426*scale;
                    double y=(holiday?(i==1?339:518):(i==1?329:578))*scale;
                    var source=new Rectangle((int)Math.Round(x-180*scale),(int)Math.Round(y-30*scale),
                        (int)Math.Round(360*scale),(int)Math.Round(60*scale));
                    if(source.Left<0||source.Right>crop.Width)return ids;
                    g.DrawImage(crop,new Rectangle(10,11+i*82,360,60),source,GraphicsUnit.Pixel);
                }
            }
            var bits=bands.LockBits(new Rectangle(0,0,bands.Width,bands.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppRgb);
            try{
                var scan=new byte[bits.Stride*bands.Height];
                Marshal.Copy(bits.Scan0,scan,0,scan.Length);
                for(int i=0;i<scan.Length;i+=4){
                    bool ink=scan[i+2]>=139&&scan[i+1]>=119&&scan[i]>=89;
                    // A grey rim beside a short title can look like a digit.
                    // Keep warm lettering and exclude grey only on boosted rows.
                    if(ink&&enhanced!=0&&(enhanced&(1<<(i/bits.Stride/82)))!=0)
                        ink=scan[i+2]-scan[i]>=13;
                    scan[i]=scan[i+1]=scan[i+2]=(byte)(ink?0:255);
                }
                Marshal.Copy(scan,0,bits.Scan0,scan.Length);
            }finally{bands.UnlockBits(bits);}
            // The band has already been scaled up once on a small HUD.
            // Too much interpolation joins Hangul strokes on boosted rows.
            bool compact=enhanced!=0&&scale<.8;
            using(var enlarged=new Bitmap(bands,compact?456:532,compact?295:344)){
                var result=ocr.Recognize(enlarged);
                if(result==null)return ids;
                var rows=new string[3];
                foreach(var line in result.Lines){
                    if(line.Words.Count==0)continue;
                    double center=line.Words.Average(w=>w.BoundingRect.Y+w.BoundingRect.Height*.5)*3/enlarged.Height;
                    int row=(int)center;
                    if(row<0||row>=3||Math.Abs(center-row-.5)>.36)continue;
                    rows[row]+=String.Concat(line.Words.Select(w=>w.Text));
                }
                for(int i=0;i<3;i++)if(rows[i]!=null){
                    string key=Key(rows[i]);
                    if(texts!=null)texts[i]=key;
                    names.TryGetValue(key,out ids[i]);
                }
            }
        }
        return ids;
    }
    // A complete Korean heading with one misread syllable is a hint, never
    // a standalone match. Do not accept prefixes, missing words or ties.
    internal static uint EnhancedHint(string text,Dictionary<string,uint> names){
        if(String.IsNullOrEmpty(text)||text.Length<2||names.ContainsKey(text)||
           text.Any(c=>c<'가'||c>'힣'))return 0;
        uint found=0;
        foreach(var pair in names){
            if(pair.Key.Length!=text.Length)continue;
            int changed=-1;
            for(int i=0;i<text.Length;i++)if(pair.Key[i]!=text[i]){
                if(changed>=0){changed=-1;break;}
                changed=i;
            }
            if(changed<0)continue;
            // On short names only one consonant or vowel may differ.
            // Hangul syllables encode 19 initials, 21 vowels and 28 finals.
            if(text.Length<5){
                int a=text[changed]-'가',b=pair.Key[changed]-'가';
                if(b<0||b>'힣'-'가'||(a/588!=b/588?1:0)+(a/28%21!=b/28%21?1:0)+(a%28!=b%28?1:0)>1)continue;
            }
            if(pair.Value==0||found!=0&&found!=pair.Value)return 0;
            found=pair.Value;
        }
        return found;
    }
    static int HeadingSlot(Label p,double step,bool holiday){
        if(p.H<.015||p.H>.091)return -1;
        int i=(int)Math.Round((p.X-.5)/step)+1;
        if(i<0||i>2||Math.Abs(p.X-.5-(i-1)*step)>=.039)return -1;
        double y=holiday?(i==1?.449:.688):(i==1?.435:.77);
        return Math.Abs(p.Y-y)<.06?i:-1;
    }
    // Reuse the two OCR sizes if the isolated band lost a letter. Only a
    // heading over this slot counts. Conflicting candidates veto the retry.
    static bool AddHint(Label[] parts,int slot,double step,Dictionary<string,uint> names,ref uint hint){
        if(parts==null)return true;
        foreach(var p in parts){
            if(HeadingSlot(p,step,false)!=slot)continue;
            var exact=Match(p,names);
            uint id=exact!=null?exact.Id:EnhancedHint(p.Text,names);
            if(id==0)continue;
            if(hint!=0&&id!=hint)return false;
            hint=id;
        }
        return true;
    }
    static bool AgreesWithKnown(Label[] parts,Dictionary<string,uint> names,uint[] icons,double step,bool holiday){
        if(parts==null)return false;
        foreach(var p in parts){
            int i=HeadingSlot(p,step,holiday);
            uint id;
            if(i>=0&&icons[i]!=0&&names.TryGetValue(p.Text,out id)&&id==icons[i])return true;
        }
        return false;
    }
    static bool Disagrees(Label[] parts,Dictionary<string,uint> names,uint[] icons,double step,bool holiday){
        foreach(var p in parts){
            int i=HeadingSlot(p,step,holiday);
            if(i<0)continue;
            var hit=Match(p,names);
            if(hit!=null&&hit.Id!=0&&hit.Id!=icons[i])return true;
        }
        return false;
    }
    static bool SelectionCount(Label p){
        return p.X<.30&&p.Y<.36&&DraftAnchor.IsMatch(p.Text)&&
            (p.Text.Contains("중")||p.Text.StartsWith("cho",StringComparison.Ordinal));
    }
    internal DraftRead RecoverHeadings(Bitmap crop,Dictionary<string,uint> names,HashSet<uint> brokers,
                                       Label[] primary,Label[] other,FrameIcons frame=null){
        if(brokers==null||primary.Length>130||other!=null&&other.Length>130)return null;
        double step=426.0*crop.Height/(734*crop.Width);
        if(step<.17||step>.41)return null;
        var parts=WheelPrompt(primary,step)?primary:other;
        if(parts==null||!WheelPrompt(parts,step)||parts.Any(p=>ShopAnchor.IsMatch(p.Text)))return null;
        bool counter=primary.Any(SelectionCount)||other!=null&&other.Any(SelectionCount);
        if(frame==null)frame=new FrameIcons(crop,names);
        // Some icons need a separate texture comparison. Always
        // require at least two independently identified icons before accepting.
        DraftRead incomplete=null;
        for(int layout=0;layout<3;layout++){
            bool broker=layout!=1,holiday=layout==0;
            bool selection=counter&&!broker;
            if(!broker&&parts.Any(p=>BrokerAnchor.IsMatch(p.Text)))continue;
            var icons=new uint[3];
            int enhanced=0;
            bool covered=false;
            for(int i=0;i<3;i++){
                icons[i]=frame.Get(i,broker,holiday);
                if(icons[i]!=0)continue;
                double x=.5+(i-1)*step,y=i==1?.30:.59;
                if(HasDescription(primary,x,y,step)||other!=null&&HasDescription(other,x,y,step)){
                    covered=true;break;
                }
                if(!broker&&DraftEnhanced.Visible(crop,i))enhanced|=1<<i;
                if(i==1&&icons[0]==0&&icons[1]==0&&enhanced==0&&!selection)break;
            }
            int known=icons.Count(id=>id!=0);
            if(covered||known==3||known<2&&enhanced==0&&!selection||
               icons.Where(id=>id!=0).Distinct().Count()!=known)continue;
            var texts=new string[3];
            var titles=IsolatedTitles(crop,names,holiday,texts,enhanced);
            bool conflict=false,agreement=false;
            for(int i=0;i<3;i++)if(icons[i]!=0&&titles[i]!=0){
                if(titles[i]!=icons[i])conflict=true;else agreement=true;
            }
            if(conflict)continue;
            if(!broker){
                // A strong texture comparison can replace missing text.
                // Keep the normal (unshaded) threshold stricter and never
                // promote a conflicting heading or a duplicate icon.
                int verified=known;
                for(int i=0;i<3;i++){
                    if(icons[i]!=0)continue;
                    bool boosted=(enhanced&(1<<i))!=0;
                    uint hint=titles[i];
                    if(boosted){
                        if(hint==0)hint=EnhancedHint(texts[i],names);
                        if(!AddHint(primary,i,step,names,ref hint)||!AddHint(other,i,step,names,ref hint)){
                            conflict=true;break;
                        }
                    }
                    uint pattern=QuickBuy.DraftTexture(crop,i,names,boosted);
                    if(pattern!=0&&hint!=0&&pattern!=hint){conflict=true;break;}
                    uint id=pattern;
                    if(id!=0)verified++;
                    else if(boosted)id=QuickBuy.EnhancedIcon(crop,i,names,hint);
                    if(id==0)continue;
                    if(brokers.Contains(id)||icons.Contains(id)){conflict=true;break;}
                    icons[i]=id;
                    agreement|=titles[i]==id;
                }
                if(conflict)continue;
                // Multiple unreadable titles require the actual selection
                // counter as well as three strong, distinct icon matches.
                if(verified==3&&(known>=2||selection))
                    agreement=true;
            }
            agreement=agreement||AgreesWithKnown(primary,names,icons,step,holiday)||
                AgreesWithKnown(other,names,icons,step,holiday);
            if(icons.Count(id=>id!=0)<2||!agreement&&known<2)continue;
            int missing=Array.IndexOf(icons,0u);
            if(missing<0&&!agreement)continue;
            if(missing>=0){
                // A failed retry can identify the uncertain slot without
                // supplying an unverified choice to the recommendation engine.
                if(!agreement||titles[missing]==0||brokers.Contains(titles[missing])!=broker||icons.Contains(titles[missing])){
                    if(incomplete==null)incomplete=new DraftRead{Covered=missing,RetryTitle=true,Arc=true,Broker=broker,
                        Ids=icons,Enhanced=new bool[3]};
                    continue;
                }
                icons[missing]=titles[missing];
            }
            if(Disagrees(primary,names,icons,step,holiday)||other!=null&&Disagrees(other,names,icons,step,holiday))continue;
            var read=new DraftRead{Arc=true,Broker=broker,Ids=icons,Enhanced=new bool[3]};
            for(int i=0;i<3;i++)ReadRewards(read,parts,crop,names,i,.5+(i-1)*step,i==1?.435:.77,step);
            return WithRollCount(read,primary,other);
        }
        return WithRollCount(incomplete,primary,other);
    }
 }
}
