using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;
class MeasureMotion {
    static int[] Cuts(int[] sums,int count) {
        var result=new int[count+1];
        result[count]=sums.Length;
        for(int i=1;i<count;i++) {
            int middle=i*sums.Length/count,best=int.MaxValue;
            for(int x=middle-sums.Length/count/6;x<=middle+sums.Length/count/6;x++) {
                int score=sums[x]*10000+Math.Abs(x-middle);
                if(score<best){best=score;result[i]=x;}
            }
        }
        return result;
    }
    static void Main(){
        foreach(var path in Directory.GetFiles("Assets/Art/Motion","*.png")){
            var name=Path.GetFileNameWithoutExtension(path);
            Run(name,path,name=="Cook"||name=="Finish"||name=="BarMotion"?3:5,name=="BarMotion"?5:4);
        }
    }
    static void Run(string name,string path,int rows,int cols) {
        using(var bmp=new Bitmap(path)) {
            int w=bmp.Width,h=bmp.Height;
            var raw=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            var data=new byte[raw.Stride*h];
            Marshal.Copy(raw.Scan0,data,0,data.Length);
            bmp.UnlockBits(raw);
            var total=new int[h];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++) if(data[(y*w+x)*4+3]>140) total[y]++;
            var ys=Cuts(total,rows);
            Console.WriteLine("        static readonly MotionAtlas "+name+" = new MotionAtlas(\"Motion/"+name+"\","+w+","+h+","+cols+",");
            for(int r=0;r<rows;r++) {
                var columns=new int[w];
                for(int y=ys[r];y<ys[r+1];y++) for(int x=0;x<w;x++) if(data[(y*w+x)*4+3]>140) columns[x]++;
                var xs=Cuts(columns,cols);
                Console.Write("            ");
                for(int c=0;c<cols;c++) {
                    int l=w,t=h,b=0,rr=0;
                    for(int y=ys[r];y<ys[r+1];y++) for(int x=xs[c];x<xs[c+1];x++)
                        if(data[(y*w+x)*4+3]>115) {l=Math.Min(l,x);t=Math.Min(t,y);b=Math.Max(b,y);rr=Math.Max(rr,x);}
                    Console.Write(l+","+t+","+(rr-l+1)+","+(b-t+1)+(c==cols-1?(r==rows-1?");":","):",  "));
                }
                Console.WriteLine();
            }
        }
    }
}

