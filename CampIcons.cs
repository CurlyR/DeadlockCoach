using System;
using System.Runtime.InteropServices;
using D=System.Drawing;
using DI=System.Drawing.Imaging;

namespace LaneCoach {
 partial class Coach {
    // In both orientations the native symbol points up. The triangle sits
    // higher as bars are added underneath it (small 0, medium 1, large 2).
    const int CampPatch=24;
    static int CampRow(byte[] mask,int p){
        return mask[p-3]+mask[p-2]+mask[p-1]+mask[p]+mask[p+1]+mask[p+2];
    }
    static bool CampTriangle(byte[] mask,int p,int tier){
        // p is the right half of the base's centre. Require a tapered top,
        // a broad base and dark shoulders to reject hollow vault squares.
        int n=CampPatch,tip=p-4*n;
        if(mask[p]+mask[p-1]!=2||CampRow(mask,p)<5||CampRow(mask,p-n)<3)return false;
        if(mask[tip+n-1]+mask[tip+n]+mask[tip+2*n-1]+mask[tip+2*n]<3)return false;
        if(mask[tip-3]+mask[tip+2]+mask[tip+n-3]+mask[tip+n+2]>1||
           mask[p-5]+mask[p+4]+mask[p-n-5]+mask[p-n+4]>1)return false;
        if(CampRow(mask,p+n)>2&&CampRow(mask,p+2*n)>2)return false;
        int first=Math.Max(CampRow(mask,p+2*n),Math.Max(CampRow(mask,p+3*n),CampRow(mask,p+4*n)));
        if(tier==0)return first<3;
        // A vault directly below a medium camp can share the same band
        // as the second bar. Only demand a second bar for large camps.
        if(first<4)return false;
        return tier==1||Math.Max(CampRow(mask,p+5*n),Math.Max(CampRow(mask,p+6*n),CampRow(mask,p+7*n)))>=4;
    }
    static sbyte CampPatchState(DI.BitmapData data,int side,int cx,int cy,int tier,
                                int[] row,int[] columns,byte[] mask){
        // Sample only the 24x24 neighbourhood in the 424-unit HUD grid.
        const int half=CampPatch/2;
        int x0=(cx-half)*side/424,bright=0;
        for(int x=0;x<CampPatch;x++)columns[x]=((cx+x-half)*2+1)*side/848-x0;
        for(int y=0;y<CampPatch;y++){
            int sourceY=((cy+y-half)*2+1)*side/848;
            Marshal.Copy(IntPtr.Add(data.Scan0,sourceY*data.Stride+4*x0),row,0,columns[CampPatch-1]+1);
            for(int x=0;x<CampPatch;x++){
                int c=row[columns[x]],r=(c>>16)&255,g=(c>>8)&255,b=c&255;
                mask[y*CampPatch+x]=(byte)(g>=119&&g<=207&&r>g-49&&r<=g+7&&b>=g-38&&b<=g+12?1:0);
                if(x>=half-4&&x<half+4&&y>=half-4&&y<half+4&&
                   (g>=94||r>=105||b>=105))bright++;
            }
        }
        int basePoint=(half+1-tier)*CampPatch+half;
        for(int y=-3;y<=2;y++)for(int x=-2;x<=2;x++)
            if(CampTriangle(mask,basePoint+y*CampPatch+x,tier))return 1;
        // A partly covered symbol, bright terrain or a player portrait
        // provides no evidence that the camp was cleared.
        return (sbyte)(bright<2?-1:0);
    }
    static bool CampBasesAligned(DI.BitmapData data,int side){
        // Check both ends of both Patron arcs, away from the centre
        // where a returning player's portrait often hides the icon.
        for(int i=0;i<4;i++){
            int x=i==0?214:i==1?258:i==2?169:215;
            int y=i<2?42:380;
            int c=Marshal.ReadInt32(data.Scan0,(y*side/424)*data.Stride+4*(x*side/424));
            int r=(c>>16)&255,g=(c>>8)&255,b=c&255;
            if(i<2?!(r>=170&&g<120&&b<95):!(r>=219&&g>198&&b>164))return false;
        }
        return true;
    }
    internal static sbyte[] ReadCampIcons(D.Bitmap crop,bool flip){
        var result=new sbyte[jungle.Length];
        if(crop==null||crop.Width<244||crop.Width!=crop.Height||crop.Width>4096)return result;
        int side=crop.Width,found=0,weak=0;
        var row=new int[CampPatch*side/424+2];
        var columns=new int[CampPatch];
        var mask=new byte[CampPatch*CampPatch];
        var bits=crop.LockBits(new D.Rectangle(0,0,side,side),DI.ImageLockMode.ReadOnly,DI.PixelFormat.Format32bppRgb);
        try{
            for(int i=0;i<jungle.Length;i++){
                // This runs on the capture thread. Use value coordinates
                // instead of the UI thread's RotateTransform.
                var site=jungle[i];
                double x=site.Position.X,y=site.Position.Y;
                int cx=(int)Math.Round(flip?2*SlotCenterX-x:x+1);
                int cy=(int)Math.Round(flip?2*SlotCenterY-y-1:y+2);
                result[i]=CampPatchState(bits,side,cx,cy,site.Tier,row,columns,mask);
                if(result[i]>0){found++;if(site.Tier==0)weak++;}
            }
            // Several camps have near-symmetric counterparts. Without a
            // group of independent matches, a crop shift cannot prove a clear.
            // At 2-5 minutes even a single small camp may be all that remains.
            if(found<7){
                bool early=weak>0&&CampBasesAligned(bits,side);
                for(int i=0;i<result.Length;i++)
                    if(!early||jungle[i].Tier!=0)result[i]=0;
            }
        }finally{crop.UnlockBits(bits);}
        return result;
    }
 }
}
