using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LaneCoach {
 // The 16%-84% draft crop has three wheel slots. Only inspect the small
 // EnhancedIndicator under the item name. Rare, Legendary and Bonus are
 // independent tags above the item, and a bonus may have its own arrow.
 // https://github.com/SteamTracking/GameTracking-Deadlock/blob/master/game/citadel/pak01_dir/panorama/styles/citadel_item_draft_option.css
 internal static class DraftEnhanced {
    static bool Ink(int pixel){
        int b=pixel&255,g=(pixel>>8)&255,r=(pixel>>16)&255;
        // #3fdcff and its antialiased edges. Exclude the green Rare ring,
        // white lettering, dark shadows and desaturated panel backgrounds.
        return b>=171&&g>=137&&g-r>=68&&b-r>=93&&b-g>=9&&b-g<=78;
    }
    internal static bool Visible(Bitmap crop,int slot){
        if(crop==null||slot<0||slot>2||crop.Height<200||crop.Height>4096)return false;
        double scale=crop.Height/734.0;
        double cx=crop.Width*.5+(slot-1)*426*scale,cy=(slot==1?370:616)*scale;
        const int w=184,h=42;
        int left=(int)Math.Floor(cx-w*.5*scale),top=(int)Math.Floor(cy-h*.5*scale);
        var box=Rectangle.FromLTRB(left,top,(int)Math.Ceiling(cx+w*.5*scale),(int)Math.Ceiling(cy+h*.5*scale));
        if(left<0||top<0||box.Right>crop.Width||box.Bottom>crop.Height)return false;
        var row=new int[box.Width];
        var column=new int[w];
        for(int x=0;x<w;x++)column[x]=(int)(cx+(x+.5-w*.5)*scale)-left;
        var bits=crop.LockBits(box,ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            int letters=0,arrow=0,rows=0,arrowRows=0,strokes=0;
            for(int y=0;y<h;y++){
                int source=(int)(cy+(y+.5-h*.5)*scale)-top;
                Marshal.Copy(IntPtr.Add(bits.Scan0,source*bits.Stride),row,0,row.Length);
                int runs=0,width=0,before=0,after=0;
                for(int x=0;x<w;x++){
                    if(!Ink(row[column[x]])){width=0;continue;}
                    if(++width==2)runs++;
                    if(x<w/2-4)before++;
                    // The narrow Korean arrow starts a little closer to the centre.
                    if(x>=w/2+19)after++;
                }
                // The right-hand arrow is beside the label. Allow for the
                // shorter Korean word, the longer English word and tilt.
                if(after>=2&&after<=40){arrowRows++;arrow+=after;}
                if(before>=4&&before<=61&&runs>=3){
                    letters+=before;rows++;
                    if(runs>=4&&after>=2)strokes++;
                }
            }
            // Downsampling a short Korean label to 720p can merge two strokes.
            // Require additional ink on both sides before accepting that case.
            bool compact=scale<.8&&strokes>=2&&rows>=10&&letters>=125&&arrowRows>=7&&arrow>=31;
            return rows>=6&&letters>=55&&arrowRows>=5&&arrow>=29&&(strokes>=3||compact);
        }finally{crop.UnlockBits(bits);}
    }
 }
}
