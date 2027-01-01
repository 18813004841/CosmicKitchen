$ErrorActionPreference='Stop'
# Rebuild the illustrated city atlases with PowerShell 7. No imported source images.
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives,System.ComponentModel.Primitives,System.Private.Windows.Core,System.Private.Windows.GdiPlus,System.Collections -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public class CityInk {
    const int Ink=0x242337;
    Graphics g;
    Random rng=new Random(142);
    float R(float a,float b)=>a+(float)rng.NextDouble()*(b-a);
    Color C(int n)=>Color.FromArgb(255,n>>16,n>>8&255,n&255);
    void Poly(int fill,float stroke,params PointF[] p){
        if(fill>=0)using(var b=new SolidBrush(C(fill)))g.FillPolygon(b,p);
        if(stroke!=0)using(var pen=new Pen(C(stroke<0?fill:Ink),Math.Abs(stroke))){
            pen.LineJoin=LineJoin.Round;
            if(stroke>0)g.DrawPolygon(pen,p);else g.DrawLines(pen,p);
        }
    }
    void Path(int fill,float stroke,params float[] a){
        var p=new PointF[a.Length/2];
        for(int i=0;i<p.Length;i++)p[i]=new PointF(a[2*i],a[2*i+1]);
        Poly(fill,stroke,p);
    }
    void Line(int color,float w,params float[] a){
        using(var pen=new Pen(C(color),w)){
            pen.LineJoin=LineJoin.Round;pen.EndCap=pen.StartCap=LineCap.Round;
            for(int i=2;i<a.Length;i+=2)g.DrawLine(pen,a[i-2],a[i-1],a[i],a[i+1]);
        }
    }
    void Rock(float x,float y,float s,int n){
        var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(s,s);
        int side=n==1?0x675562:0x555569, top=n==1?0xcf9877:0xaaa3a1;
        float a=R(-45,22);
        Path(side,0,-131,21,-91,-70,a,-104,85,-83,139,-9,116,53,2,78,-101,64);
        Path(0x39394c,0,2,78,44,29,85,-83,139,-9,116,53);
        Path(top,0,-131,21,-91,-70,a,-104,85,-83,44,-24,-29,-19,-72,23);
        Path(0xe4c8a3,0,-131,21,-91,-70,a,-104,-69,-57,-86,-16);
        Path(0x787485,0,-72,23,-29,-19,44,-24,44,29,2,78);
        Line(Ink,5,26,-92,7,-65,14,-53,-13,-21,-19,13);
        Line(Ink,5,-106,3,-87,0);
        Poly(-1,9,new PointF(-131,21),new PointF(-91,-70),new PointF(a,-104),new PointF(85,-83),new PointF(139,-9),new PointF(116,53),new PointF(2,78),new PointF(-101,64));
        g.Restore(state);
    }
    void Branch(float w,params float[] p){
        Line(Ink,w+10,p);Line(0x79464a,w,p);
        for(int i=0;i<p.Length;i+=2)p[i]-=w*.23f;
        Line(0xca7850,w*.28f,p);
    }
    void Cluster(float x,float y,float s,bool gold){
        var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(s,s);
        int dark=gold?0x9b443c:0x285451,mid=gold?0xe57838:0x53854c,light=gold?0xffb840:0x99bc49,hi=gold?0xffdc76:0xcdda63;
        Path(dark,7,-81,31,-98,3,-79,-26,-86,-40,-38,-70,-7,-64,21,-81,58,-63,63,-42,86,-32,79,-18,99,17,65,42,69,56,29,67,6,59,-31,76,-69,59,-59,43);
        Path(mid,0,-77,29,-93,3,-74,-25,-81,-37,-39,-66,-8,-60,23,-76,55,-60,59,-40,82,-29,72,-17,79,6,48,27,27,14,6,43,-10,27,-39,48,-39,23);
        Path(light,0,-92,3,-72,-24,-77,-36,-38,-65,-6,-58,22,-73,52,-59,42,-39,61,-28,28,-13,4,-22,-12,1,-42,-7,-66,18,-59,0);
        Path(hi,0,-75,-33,-37,-62,-10,-56,-35,-46,-33,-36,-53,-40);
        for(int i=0;i<8;i++){
            float a=R(-65,57),b=R(-37,33);
            Path(i%2==0?light:dark,0,a,b,a+18,b-10,a+10,b+2,a-1,b+5);
        }
        g.Restore(state);
    }
    void Nature(int i){
        if(i<3){
            Path(0x673f43,7,134,364,186,320,190,218,225,201,227,306,278,351,220,340,201,374,186,347);
            Branch(29,200,334,210,267,183,208,213,125,202,71);
            Branch(15,202,266,125,211,114,151,75,105);
            Branch(9,115,174,69,148,60,123);
            Branch(14,193,220,277,172,301,104,326,88);
            Branch(10,279,170,343,143,357,113);
            Branch(9,205,143,158,88,158,52);
            if(i==2){
                Branch(8,204,99,255,48,268,45);
                Branch(9,129,211,77,213,52,176);
                Cluster(310,91,.44f,true);Cluster(80,187,.32f,true);
                Rock(246,349,.22f,0);
            }else{
                bool gold=i==1;
                Cluster(115,134,.95f,gold);Cluster(293,152,1.02f,gold);
                Cluster(174,206,.92f,gold);Cluster(218,99,1.12f,gold);
            }
        }else if(i<6){
            Rock(183,200,1.12f,i-3);Rock(306,262,i==4?.64f:.51f,0);
            Rock(92,287,.39f,i-3);Rock(217,304,.26f,1);
        }else if(i<8){
            for(int j=0;j<12;j++){
                float x=R(138,262),dx=R(-116,116),y=R(61,212);
                Path(i==6?0x547145:0xbc7136,8,x,292,x+dx*.32f-36,202,x+dx,y,x+dx*.55f+21,191,x+33,286);
                Path(i==6?0xb4c955:0xffc85a,0,x,284,x+dx*.32f-26,200,x+dx,y+11);
            }
        }else{
            Path(0x955343,10,48,300,99,236,102,107,155,60,300,78,318,226,375,276,293,272,231,332,200,289,96,319);
            Path(0xd6864b,0,106,239,109,116,165,135,140,254,90,284);
            Path(0x613840,0,240,112,308,102,313,239,344,262,271,255,227,297);
            Path(0xfac979,9,102,105,144,55,270,52,310,85,272,146,147,156);
            Line(0x914642,11,146,112,171,79,248,78,263,95,241,117,191,121,183,110);
            Line(Ink,8,205,155,190,205,203,221,187,269);
        }
    }
    float ca,sa;
    PointF P(float x,float y,float z)=>new PointF(200+ca*x-sa*y,229+.74f*(sa*x+ca*y)-z*.72f);
    void Face(int fill,float stroke,params float[] xyz){
        var p=new PointF[xyz.Length/3];
        for(int k=0;k<p.Length;k++)p[k]=P(xyz[3*k],xyz[3*k+1],xyz[3*k+2]);
        Poly(fill,stroke,p);
    }
    void Car(int style,int row){
        double angle=new[]{0,.65,Math.PI/2,-.65}[row];
        ca=(float)Math.Cos(angle);sa=(float)Math.Sin(angle);
        int paint=new[]{0xe15d3e,0x32a599,0xebae40}[style];
        int deep=new[]{0x963643,0x296476,0xb0562d}[style];
        int bright=new[]{0xffaa69,0x85dfc2,0xffdc7a}[style];
        const int glass=0x274154,reflect=0x6899a2,metal=0x8b8290,bone=0xffdf9b;
        float h=style==2?129:108,tail=style==1?-10:style==0?-83:-137;
        float back=style==1?-22:style==0?-120:-154;
        Face(Ink,7,-162,-75,7,162,-75,7,162,75,7,-162,75,7);
        Face(deep,7,-164,76,10,167,76,10,168,76,58,-164,76,58);
        Face(paint,0,-157,77,31,164,77,31,164,77,56,-157,77,56);
        for(int i=-1;i<=1;i+=2){
            float x=i*112;
            for(int j=0;j<3;j++){
                var wheel=new PointF[12];
                float r=31-j*10;
                for(int k=0;k<12;k++){
                    float a=k*.523599f;
                    wheel[k]=P(x+r*(float)Math.Sin(a),81,21+r*(float)Math.Cos(a));
                }
                Poly(j==1?metal:Ink,4,wheel);
            }
        }
        Line(Ink,4,P(7,77,56).X,P(7,77,56).Y,P(7,77,16).X,P(7,77,16).Y);
        float f=sa>0?168:-164;
        Face(deep,7,f,-76,12,f,76,12,f,76,58,f,-76,58);
        Face(Ink,3,f,-66,26,f,66,26,f,66,47,f,-66,47);
        Face(metal,4,f,-81,11,f,81,11,f,81,20,f,-81,20);
        for(int i=-1;i<=1;i+=2)
            Face(sa>0?bone:0xd13832,4,f,i*39,31,f,i*69,31,f,i*69,52,f,i*39,52);
        Face(paint,6,-164,-76,58,168,-76,58,168,76,58,-164,76,58);
        Face(bright,0,-158,-72,58,160,-72,58,153,-60,58,-161,-60,58);
        Face(deep,0,94,43,58,131,37,58,149,12,58,164,20,58,164,73,58,128,72,58);
        Face(deep,3,100,-42,58,134,-39,58,116,-32,58,131,-22,58,102,-20,58);
        if(style==1){
            Face(Ink,4,-153,-62,60,-34,-62,60,-34,62,60,-153,62,60);
            for(int j=-2;j<=2;j++)Face(0x654147,2,-143,j*20-6,61,-45,j*20-6,61,-45,j*20+6,61,-143,j*20+6,61);
            Face(0xd38750,4,-126,-56,62,-106,-48,62,-67,54,62,-90,49,62);
        }
        Face(glass,6,back,71,59,tail,60,h,51,60,h,93,71,59);
        Face(bright,4,8,71,59,0,60,h,10,60,h,17,71,59);
        float roof=sa>0?51:tail,baseX=sa>0?93:back;
        Face(glass,6,baseX,-71,59,baseX,71,59,roof,60,h,roof,-60,h);
        Face(reflect,0,baseX,-59,62,baseX,-32,62,roof,-4,h,roof,-44,h);
        Face(Ink,0,baseX,12,61,baseX,49,61,roof,59,h,roof,32,h,roof,19,h-16,roof,4,h-9);
        // The broken glass follows the projection of the windshield.
        PointF Glass(float y,float t)=>P(baseX+(roof-baseX)*t,y,59+(h-59)*t);
        Poly(0x15182b,2,Glass(-21,.56f),Glass(-8,.37f),Glass(14,.46f),Glass(26,.8f),Glass(2,.71f),Glass(-19,.88f));
        using(var pen=new Pen(C(0xb4d8cf),3)){
            g.DrawLines(pen,new[]{Glass(-59,.31f),Glass(-38,.52f),Glass(-32,.42f),Glass(-12,.54f),Glass(-3,.22f),Glass(16,.07f)});
            g.DrawLines(pen,new[]{Glass(-18,.79f),Glass(-26,.71f),Glass(-35,1)});
        }
        Face(0x713938,0,162,-57,58,147,-64,58,141,-48,58,129,-53,58,136,-28,58,159,-23,58);
        Face(0x352638,0,161,-48,59,149,-54,59,151,-44,59,142,-39,59,159,-28,59);
        Face(Ink,0,41,77,55,78,77,55,64,77,39,61,77,47,50,77,37);
        Face(paint,6,tail,-60,h,51,-60,h,51,60,h,tail,60,h);
        Face(bright,0,tail+4,-56,h,44,-56,h,38,-44,h,tail+14,-36,h);
        Face(deep,0,tail+3,54,h,tail+4,7,h,tail+21,14,h,tail+18,31,h,tail+43,29,h,tail+55,56,h);
        Face(0x663842,0,tail+5,52,h,tail+8,17,h,tail+15,23,h,tail+13,41,h,tail+31,38,h,tail+36,55,h);
        for(int j=0;j<5;j++){
            float x=R(tail+8,29),y=R(-35,43);
            Face(j%2==0?deep:bright,0,x,y,h,x+R(7,19),y-3,h,x+9,y+5,h);
        }
        if(style!=2){
            Face(0x6d3737,0,47,-55,h,14,-53,h,24,-39,h,9,-28,h,38,-30,h,31,-18,h,48,-9,h);
            Face(0x452b36,0,46,-49,h,28,-46,h,36,-39,h,27,-35,h,46,-31,h);
            Face(0x56303a,0,5,-15,h,-4,1,h,15,10,h,5,15,h,21,26,h,0,18,h,7,11,h,-12,2,h);
        }
        if(style==2){
            Face(bone,4,-98,-48,h,-67,-48,h,-67,48,h,-98,48,h);
            Face(bone,0,-126,-14,h,-37,-14,h,-37,14,h,-126,14,h);
            Face(deep,4,-17,-54,h,1,-54,h,1,55,h,-17,55,h);
        }
    }
    void Atlas(string file,int rows,int size,Action<int> draw){
        using(var bmp=new Bitmap(3*size,rows*size))
        using(g=Graphics.FromImage(bmp)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int i=0;i<3*rows;i++){
                g.ResetTransform();g.TranslateTransform((i%3)*size,(i/3)*size);
                draw(i);
            }
            bmp.Save(file,ImageFormat.Png);
        }
    }
    public static void Build(string path){
        var art=new CityInk();
        art.Atlas(path+"/InkDebris.png",3,418,art.Nature);
        art.Atlas(path+"/InkWrecks.png",4,400,i=>art.Car(i%3,i/3));
    }
}
'@
[CityInk]::Build((Resolve-Path "$PSScriptRoot/../Assets/Art/Resources/World").Path)

