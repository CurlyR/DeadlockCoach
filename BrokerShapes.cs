using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace LaneCoach {
 sealed partial class QuickBuy {
    // Only draft recognition needs these fingerprints. Keep seasonal
    // rewards out of the shop, recipe graph and normal quick-buy matcher.
    static class BrokerIndex {
        internal static readonly ShopItem[] All=Load();
        internal static readonly ShopItem[] Rows=RowIndex(false),RoundRows=RowIndex(true);
        static ShopItem[] RowIndex(bool round){
            var rows=new List<ShopItem>();
            foreach(var item in All){
                var features=(double[])item.Features.Clone();
                if(RowContrast(features,round))rows.Add(new ShopItem{Id=item.Id,Features=features});
            }
            return rows.ToArray();
        }
        static ShopItem[] Load(){
            var found=new HashSet<uint>();
            var items=new List<ShopItem>();
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("broker-shapes.tsv"))
            using(var reader=new StreamReader(stream)){
                string line;
                while((line=reader.ReadLine())!=null){
                    string[] row=line.Split('\t');
                    uint id;
                    if(row.Length!=2||!uint.TryParse(row[0],out id)||id==0||!found.Add(id)||
                       row[1].Length!=129||row[1].Any(c=>"0123456789abcde".IndexOf(c)<0))
                        throw new InvalidDataException("Bad Broker icon index");
                    var f=row[1].Select(c=>(double)("0123456789abcde".IndexOf(c)-7)).ToArray();
                    double length=Math.Sqrt(f.Sum(v=>v*v));
                    if(length==0)throw new InvalidDataException("Empty Broker icon");
                    items.Add(new ShopItem{Id=row[0],Features=f.Select(v=>v/length).ToArray()});
                }
            }
            return items.ToArray();
        }
    }
    internal static IEnumerable<ShopItem> BrokerShapes{get{return BrokerIndex.All;}}
    // A translucent tooltip changes the brightness of entire horizontal
    // bands. Compare local contrast within each row of the 12x12 features.
    static bool RowContrast(double[] features,bool round){
        int i=0;
        double norm=0;
        for(int y=0;y<12;y++){
            int first=i,count=0;
            double sum=0;
            for(int x=0;x<12&&x-y<=6;x++,i++){
                if(round&&(x-5.5)*(x-5.5)+(y-5.5)*(y-5.5)>26){
                    features[i]=0;
                    continue;
                }
                if(count==0)first=i;
                sum+=features[i];count++;
            }
            for(int j=first;j<first+count;j++){
                double v=features[j]=count<3?0:features[j]-sum/count;
                norm+=v*v;
            }
        }
        if(norm<.02)return false;
        double length=Math.Sqrt(norm);
        for(int k=0;k<features.Length;k++)features[k]/=length;
        return true;
    }
    // Only corroborate the same candidate from both normal comparisons.
    bool ConfirmBrokerRows(string expected){
        for(int pass=0;pass<2;pass++){
            bool round=pass==1;
            ShopItem best=null;double high=0,second=0;
            for(int dx=-2;dx<=2;dx+=2)
            for(int dy=-4;dy<=4;dy+=2)
            for(int size=128;size<=140;size+=4){
                if(!Feature((80+dx)/1080.0,(80-dy)/1080.0,size/1080.0)||!RowContrast(vector,round))continue;
                RankBroker(ref best,ref high,ref second,round?BrokerIndex.RoundRows:BrokerIndex.Rows);
            }
            if(best!=null&&high>=(round?.92:.88)&&high-second>=(round?.08:.12))return best.Id==expected;
        }
        return false;
    }
    void RankBroker(ref ShopItem best,ref double high,ref double second,ShopItem[] catalog=null){
        foreach(var item in catalog??BrokerIndex.All){
            double score=Score(item);
            if(score>high){
                if(item!=best)second=high;
                best=item;high=score;
            }else if(item!=best&&score>second)second=score;
        }
    }
 }
}
