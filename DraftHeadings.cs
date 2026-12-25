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
    internal uint[] IsolatedTitles(Bitmap crop,Dictionary<string,uint> names,bool holiday,string[] texts=null){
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
                    scan[i]=scan[i+1]=scan[i+2]=(byte)(ink?0:255);
                }
                Marshal.Copy(scan,0,bits.Scan0,scan.Length);
            }finally{bands.UnlockBits(bits);}
            using(var enlarged=new Bitmap(bands,532,344)){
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
        if(String.IsNullOrEmpty(text)||text.Length<5||names.ContainsKey(text)||
           text.Any(c=>c<'가'||c>'힣'))return 0;
        uint found=0;
        foreach(var pair in names){
            if(pair.Key.Length!=text.Length)continue;
            int errors=0;
            for(int i=0;i<text.Length;i++)if(pair.Key[i]!=text[i]&&++errors>1)break;
            if(errors!=1)continue;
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
    static bool AgreesWithKnown(Label[] parts,Dictionary<string,uint> names,uint[] icons,double step,int missing){
        if(parts==null)return false;
        foreach(var p in parts){
            int i=HeadingSlot(p,step,false);
            uint id;
            if(i>=0&&i!=missing&&names.TryGetValue(p.Text,out id)&&id==icons[i])return true;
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
    internal DraftRead RecoverHeadings(Bitmap crop,Dictionary<string,uint> names,HashSet<uint> brokers,
                                       Label[] primary,Label[] other,FrameIcons frame=null){
        if(brokers==null||primary.Length>130||other!=null&&other.Length>130)return null;
        double step=426.0*crop.Height/(734*crop.Width);
        if(step<.17||step>.41)return null;
        var parts=WheelPrompt(primary,step)?primary:other;
        if(parts==null||!WheelPrompt(parts,step)||parts.Any(p=>ShopAnchor.IsMatch(p.Text)))return null;
        if(frame==null)frame=new FrameIcons(crop,names);
        // Only use the extra OCR pass when two independent icons establish
        // the layout. Never infer a third name from the pair or its tier.
        for(int layout=0;layout<3;layout++){
            bool broker=layout!=1,holiday=layout==0;
            if(!broker&&parts.Any(p=>BrokerAnchor.IsMatch(p.Text)))continue;
            var icons=new uint[3];
            for(int i=0;i<3;i++){
                icons[i]=frame.Get(i,broker,holiday);
                if(i==1&&icons[0]==0&&icons[1]==0)break;
            }
            if(icons.Distinct().Count()!=3||!icons.Contains(0u))continue;
            int missing=Array.IndexOf(icons,0u);
            double x=.5+(missing-1)*step,y=missing==1?.30:.59;
            if(HasDescription(primary,x,y,step)||other!=null&&HasDescription(other,x,y,step))continue;
            var texts=new string[3];
            var titles=IsolatedTitles(crop,names,holiday,texts);
            bool conflict=false,agreement=false;
            for(int i=0;i<3;i++)if(i!=missing&&titles[i]!=0){
                if(titles[i]!=icons[i])conflict=true;else agreement=true;
            }
            if(conflict)continue;
            if(!broker&&DraftEnhanced.Visible(crop,missing)){
                // Resampling can damage a different title in the isolated
                // bands. An exact name over its own known icon still counts.
                agreement=agreement||AgreesWithKnown(primary,names,icons,step,missing)||
                    AgreesWithKnown(other,names,icons,step,missing);
                if(agreement&&titles[missing]==0){
                    uint hint=EnhancedHint(texts[missing],names);
                    if(hint!=0&&!brokers.Contains(hint)&&!icons.Contains(hint)&&QuickBuy.ConfirmEnhanced(crop,missing,names,hint))
                        titles[missing]=hint;
                }
            }
            // A failed retry can still tell the player which slot is being
            // checked. It must never be scored as a complete choice.
            if(!agreement||titles[missing]==0||brokers.Contains(titles[missing])!=broker||icons.Contains(titles[missing]))
                return WithRollCount(new DraftRead{Covered=missing,RetryTitle=true,Arc=true,Broker=broker,
                    Ids=icons,Enhanced=new bool[3]},parts);
            icons[missing]=titles[missing];
            if(Disagrees(primary,names,icons,step,holiday)||other!=null&&Disagrees(other,names,icons,step,holiday))continue;
            var read=new DraftRead{Arc=true,Broker=broker,Ids=icons,Enhanced=new bool[3]};
            for(int i=0;i<3;i++)ReadRewards(read,parts,crop,names,i,.5+(i-1)*step,i==1?.435:.77,step);
            return WithRollCount(read,parts);
        }
        return null;
    }
 }
}
