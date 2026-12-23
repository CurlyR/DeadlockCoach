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
    void RankBroker(ref ShopItem best,ref double high,ref double second){
        foreach(var item in BrokerIndex.All){
            double score=Score(item);
            if(score>high){
                if(item!=best)second=high;
                best=item;high=score;
            }else if(item!=best&&score>second)second=score;
        }
    }
 }
}
