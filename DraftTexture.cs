using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace LaneCoach {
 sealed partial class QuickBuy {
    // The animated cyan sheen adds a smooth gradient even inside round
    // icons. Subtract a fitted quadratic surface from both sides of the
    // comparison, preserving the smaller details that distinguish items.
    static class TextureIndex {
        static readonly double[][] basis=BuildBasis();
        internal static readonly ShopItem[] Items=ShopBook.All.Concat(BrawlIndex.All).ToArray();
        internal static readonly double[][] Patterns=Items.Select(item=>{
            var pattern=new double[roundCells.Length];
            Project(item.Features,pattern);
            return pattern;
        }).ToArray();

        internal static double Dot(double[] a,double[] b){
            double d=0;
            for(int j=0;j<a.Length;j++)d+=a[j]*b[j];
            return d;
        }
        static bool Normalize(double[] v,double[][] axes,int count){
            for(int k=0;k<count;k++){
                var q=axes[k];
                double d=Dot(v,q);
                for(int j=0;j<v.Length;j++)v[j]-=d*q[j];
            }
            double norm=Math.Sqrt(Dot(v,v));
            if(norm<.02)return false;
            for(int j=0;j<v.Length;j++)v[j]/=norm;
            return true;
        }
        static double[][] BuildBasis(){
            var axes=new double[6][];
            for(int k=0;k<axes.Length;k++)axes[k]=new double[roundCells.Length];
            int index=0,j=0;
            for(int y=0;y<12;y++)for(int x=0;x<12&&x-y<=6;x++,index++){
                if(j>=roundCells.Length||index!=roundCells[j])continue;
                double u=x-5.5,v=y-5.5;
                axes[0][j]=1;axes[1][j]=u;axes[2][j]=v;
                axes[3][j]=u*v;axes[4][j]=u*u;axes[5][j]=v*v;
                j++;
            }
            for(int k=0;k<axes.Length;k++)Normalize(axes[k],axes,k);
            return axes;
        }
        internal static bool Project(double[] source,double[] v){
            for(int j=0;j<v.Length;j++)v[j]=source[roundCells[j]];
            return Normalize(v,basis,basis.Length);
        }
    }
    ShopItem TextureWinner(double[] pattern,double minimum,double lead){
        int best=-1;
        double first=0,second=0;
        var catalog=TextureIndex.Patterns;
        // Small offsets for HUD rounding. Count only distinct runners-up.
        for(int dx=-2;dx<=2;dx+=2)
        for(int dy=-2;dy<=2;dy+=2)
        for(int size=132;size<=136;size+=4){
            if(!Feature((80+dx)/1080.0,(80-dy)/1080.0,size/1080.0)||!TextureIndex.Project(vector,pattern))continue;
            for(int i=0;i<catalog.Length;i++){
                double score=TextureIndex.Dot(pattern,catalog[i]);
                if(score>first){
                    if(i!=best)second=first;
                    best=i;first=score;
                }else if(i!=best&&score>second)second=score;
            }
        }
        return first>=minimum&&first-second>=lead?TextureIndex.Items[best]:null;
    }
    // Only for a missing offer. Both luminance and red must independently
    // clear the score and separation thresholds. Expect more detail when
    // there is no visible enhancement wash.
    internal static uint DraftTexture(Bitmap crop,int slot,Dictionary<string,uint> names,bool boosted){
        var tile=DraftTile(crop,slot,false);
        var pattern=new double[roundCells.Length];
        var item=tile.TextureWinner(pattern,boosted?.75:.90,boosted?.17:.18);
        uint id;
        if(item==null||!uint.TryParse(item.Id,out id)||!names.ContainsValue(id))return 0;
        for(int i=0;i<tile.data.Length;i+=4)tile.data[i]=tile.data[i+1]=tile.data[i+2];
        return tile.TextureWinner(pattern,boosted?.70:.90,boosted?.15:.18)==item?id:0;
    }
 }
}
