using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;

namespace LaneCoach {
 internal sealed class Night {
    DrawingContext g;
    Random r=new Random(30);
    static Color ColorOf(string c){return (Color)ColorConverter.ConvertFromString("#"+c);}
    static SolidColorBrush B(string c){ var b=new SolidColorBrush(ColorOf(c));b.Freeze();return b; }
    static LinearGradientBrush Linear(string a,string b,double angle){return new LinearGradientBrush(ColorOf(a),ColorOf(b),angle);}
    void Box(string c,double x,double y,double w,double h){g.DrawRectangle(B(c),null,new Rect(x,y,w,h));}
    void Circle(string c,double x,double y,double size){g.DrawEllipse(B(c),null,new Point(x,y),size,size);}
    void Stroke(string c,double w,string path){g.DrawGeometry(null,new Pen(B(c),w),Geometry.Parse(path));}
    void Area(string c,string path){g.DrawGeometry(B(c),null,Geometry.Parse(path));}
    void Light(string c,double x,double y,double size){g.DrawEllipse(new RadialGradientBrush(ColorOf(c),ColorOf("00"+c.Substring(c.Length-6))),null,new Point(x,y),size,size);}
    void Town(int lo,int hi,int minh,int maxh,string front,string side,string glass,int a,int b){
        for(int x=lo;x<hi;){
            int w=r.Next(a,b),h=r.Next(minh,maxh),y=250-h;
            int f=(int)(w*.74);
            Box(front,x,y,w,h);Box(side,x+f,y,w-f,h);
            if(r.Next(2)==1) {
                Box(front,x+3,y-6,w-6,7); Box(side,x+f-1,y-6,w-f-2,7);
                Box(front,x+8,y-10,w-15,5);
                if(r.Next(3)==1)Box(side,x+w/2,y-23,1,15);
            }else{
                Box(front,x-1,y-3,w+2,4);
                if(r.Next(3)==0)Box(side,x+w/3,y-8,w/4,5);
            }
            for(int i=4;i<f-2;i+=6)
                for(int j=6;j<h;j+=10){
                    int coin=r.Next(14);
                    if(coin<2) Box(glass,x+i,y+j,2.35,5);
                    else if(coin<7) Box(side,x+i,y+j,2.35,5);
                }
            x+=w+r.Next(-3,2);
        }
    }
    void Face(int x,int y) {
        g.PushTransform(new TranslateTransform(x,y));
        Light("ABFFA347",0,0,32);
        Circle("121F21",0,0,18);Circle("DCAE72",0,0,16.5);Circle("253332",0,0,15.3);Circle("FFDC97",0,0,13);
        for(int i=0;i<12;i++){
            g.PushTransform(new RotateTransform(i*30));
            Box("5B4330",-.6,-12.6,1.2,i%3==0?3.5:1.7);
            g.Pop();
        }
        Stroke("3A3023",1.7,"M-6 -5 L0 0 7 -7");Circle("3A3023",0,0,1.6);
        g.Pop();
    }
    void Paint(){
        g.DrawRectangle(Linear("112124","233D3A",95),null,new Rect(0,0,1074,250));
        g.DrawRectangle(Linear("142E36","5E9582",90),null,new Rect(390,0,684,250));
        Light("7B99D4AF",830,124,248);
        for(int i=0;i<105;i++) {
            int x=r.Next(540,1065),y=r.Next(1,137);
            Circle(i%4==0?"E1FFE9AE":"7792CFBD",x,y,r.NextDouble()*.94+.17);
            if(i%23==0){Box("E0FADFA0",x-2.5,y-.5,5,1);Box("E0FADFA0",x-.5,y-3.5,1,7);}
        }
        Light("71FEDB85",823,99,142);
        for(int i=0;i<3;i++)
          g.DrawEllipse(null,new Pen(B("59FFDE9B"),.8),new Point(823,99),74+i*9,74+i*9);
        g.DrawEllipse(Linear("FFF2BC","F0AD69",84),null,new Point(823,99),63,63);
        Area("5D619688","M530 92 L649 86 694 85 720 78 774 77 786 81 849 84 763 87 700 87 682 92Z M812 112 L879 107 906 103 948 102 971 110 1029 115 917 116Z");
        Area("6274A391","M550 130 L683 121 746 122 771 115 796 116 830 121 869 123 794 126 670 132Z");
        Town(405,1074,44,103,"477B72","376861","BEAD72",19,39);
        // Stepped, brass-capped towers across the river
        Area("315A57","M674 222 L674 129 680 129 680 113 688 113 694 88 700 113 708 113 708 129 713 129 713 222Z M954 232 L954 109 963 109 963 91 968 91 973 83 981 83 986 91 990 91 990 113 1002 113 1002 232Z");
        for(int i=0;i<4;i++)Box("71957B",682+i*6,135,2,28);
        Town(441,1085,46,88,"284D4D","203F41","AE9E65",20,50);
        Area("1A3437","M711 235 L711 160 724 160 724 144 731 144 731 128 741 128 746 105 751 128 761 128 761 144 766 144 766 160 777 160 777 235Z");
        for(int i=0;i<4;i++)Box("A19863",735+i*6,134,2,20);
        Box("152C2E",745,90,1.6,38);
        // Station tower
        Area("12262B","M836 250 L836 162 848 158 848 149 855 149 855 88 850 80 858 79 871 60 876 44 880 61 892 80 911 83 903 90 903 149 914 149 914 161 925 161 925 250Z");
        Area("1D3638","M856 91 L891 91 891 153 856 153Z M851 157 L891 157 891 230 851 230 Z M858 78 L876 45 884 78Z");
        Box("162C2F",875,23,1.6,36);Circle("F5BC74",876,27,2);
        Area("EAC386","M876 15 L877.6 21 883 22 877.6 23 876 29 874.4 23 869 22 874.4 21Z");
        Box("AE8A56",853,84,41,1);Box("A38355",851,152,42,1);
        Box("486157",857,90,2,57);Box("486157",889,90,2,57);
        for(int i=0;i<5;i++){
            Box("081C20",860+i*6,130,3,17);Box("C6A262",861+i*6,132,1,12);
            Box("0C1D21",856+i*7,162,4,42);Box("77684B",857+i*7,164,2,23);
        }
        Face(874,108);
        // Distant birds, hanging wires, lights and viaduct
        Area("203638","M779 59 Q784 57 787 61 Q791 55 795 56 Q789 58 787 64 Q784 60 779 59 M797 69 Q801 67 804 70 Q806 66 811 66 Q806 68 804 73 Q801 69 797 69 M810 45 Q813 44 815 47 Q817 43 821 44 Q817 45 815 49Z");
        Stroke("102529",1.6,"M566 46 Q804 266 1091 33 M566 53 Q804 273 1091 40");
        Stroke("1D3030",1.2,"M569 73 Q818 269 1083 69");
        for(int i=0;i<18;i++){
            double t=.2+i*.042,x=566*(1-t)*(1-t)+1608*t*(1-t)+1091*t*t,y=46*(1-t)*(1-t)+532*t*(1-t)+33*t*t;
            Box("182527",x,y+1,1.2,7);
        }
        Town(468,1090,19,62,"132B2E","102124","DBA76A",22,53);
        Area("0B1B20","M998 250 L998 121 1009 115 1009 90 1022 90 1022 73 1026 73 1026 89 1041 89 1041 65 1054 66 1054 58 1090 51 1090 251Z");
        for(int i=0;i<7;i++)for(int j=0;j<7;j++)Box(r.Next(5)==1?"DB9F53":"193133",1010+i*10,125+15*j,4,8);
        Box("09191C",510,208,565,12);
        for(int i=523;i<1100;i+=83){
            g.PushTransform(new TranslateTransform(i,219));
            Area("09191C","M0 0 L83 0 83 36 76 36 Q70 5 41 5 Q11 5 6 36 L0 36Z");
            for(int j=0;j<7;j++)Box("09191C",j*12,-22,1.6,12);
            g.Pop();
        }
        Box("09191C",515,197,560,2);
        Stroke("0B171B",3.2,"M964 215 L964 123 Q964 110 949 110 L939 110 939 118 M964 184 L964 78");
        Stroke("0B171B",1.5,"M944 111 Q963 121 963 135 M964 95 Q1025 91 1090 20 M964 95 Q1020 112 1084 69");
        Area("09191C","M928 123 L939 114 950 123 947 126 931 126 Z M934 135 L944 135 939 143 Z");
        Light("9BFFC85D",939,131,30);Box("FFD98B",934,125,10,10);Box("5B4530",938,125,1,11);
        var veil=Linear("162A2C","00162A2C",0);
        veil.GradientStops.Clear();
        veil.GradientStops.Add(new GradientStop(ColorOf("142728"),0));veil.GradientStops.Add(new GradientStop(ColorOf("172D2D"),.425));
        veil.GradientStops.Add(new GradientStop(ColorOf("E3182D2D"),.52));veil.GradientStops.Add(new GradientStop(ColorOf("00152A2C"),.705));
        g.DrawRectangle(veil,null,new Rect(0,0,1074,250));
    }
    public Brush Create(){
        var v=new DrawingVisual();
        using(g=v.RenderOpen()){g.PushClip(new RectangleGeometry(new Rect(0,0,1074,250)));Paint();g.Pop();}
        var bm=new RenderTargetBitmap(2148,500,192,192,PixelFormats.Pbgra32);
        bm.Render(v);bm.Freeze();return new ImageBrush(bm);
    }
 }
}
