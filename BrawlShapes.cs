using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace LaneCoach {
 sealed partial class QuickBuy {
    // Only compare these legendary items when reading a Street Brawl offer.
    // Their 129 luminance bins use the same quantization as the shop index.
    static class BrawlIndex {
        internal static readonly ShopItem[] All=Load();
        static ShopItem[] Load(){
            var result=new List<ShopItem>();
            var ids=new HashSet<uint>();
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("brawl-shapes.tsv"))
            using(var reader=new StreamReader(stream)){
                string line;
                while((line=reader.ReadLine())!=null){
                    string[] row=line.Split('\t');
                    uint id;
                    if(row.Length!=2||!uint.TryParse(row[0],out id)||id==0||!ids.Add(id)||row[1].Length!=129)
                        throw new InvalidDataException("Invalid legendary item index");
                    var features=new double[129];
                    double norm=0;
                    for(int i=0;i<features.Length;i++){
                        int bin="0123456789abcde".IndexOf(row[1][i]);
                        if(bin<0)throw new InvalidDataException("Invalid legendary item bin");
                        features[i]=bin-7;
                        norm+=features[i]*features[i];
                    }
                    if(norm==0)throw new InvalidDataException("Empty legendary icon");
                    norm=Math.Sqrt(norm);
                    for(int i=0;i<features.Length;i++)features[i]/=norm;
                    result.Add(new ShopItem{Id=row[0],Features=features});
                }
            }
            if(result.Count!=17)throw new InvalidDataException("Incomplete legendary item index");
            return result.ToArray();
        }
    }
    internal static IEnumerable<ShopItem> BrawlShapes{get{return BrawlIndex.All;}}
    void RankBrawl(ref ShopItem best,ref double high,ref double second){
        foreach(var item in BrawlIndex.All){
            double score=Score(item);
            if(score>high){
                if(item!=best)second=high;
                best=item;high=score;
            }else if(item!=best&&score>second)second=score;
        }
    }
 }
}
