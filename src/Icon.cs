// Source for the tray mark. Each size is rasterized separately, including
// the 20 and 24 pixel taskbar variants. Coordinates are normalized to 100.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;

static class Mark {
    internal static Bitmap Draw(int side){
        const int samples=8;
        int high=side*samples;
        using(var source=new Bitmap(high,high,PixelFormat.Format32bppArgb)){
            using(var g=Graphics.FromImage(source)){
                g.ScaleTransform(high/100f,high/100f);
                g.SmoothingMode=SmoothingMode.AntiAlias;
                float width=side<=20?8.4f:6.6f;
                using(var edge=new Pen(Color.FromArgb(90,100,77,22),width+2.5f))
                using(var ring=new Pen(Color.FromArgb(253,255,230,136),width))
                using(var glow=new SolidBrush(Color.FromArgb(40,255,219,96))){
                    g.FillEllipse(glow,12,12,76,76);
                    g.DrawEllipse(edge,12,12,76,76);
                    g.DrawEllipse(ring,12,12,76,76);
                }
                // Keep the leading edge upright. Optically center the stem
                // and the wider triangular head together inside the ring.
                PointF[] pointer={new PointF(35,23),new PointF(35,68),
                    new PointF(46,58),new PointF(55,77),new PointF(65,72),
                    new PointF(56,54),new PointF(71,54)};
                using(var outline=new Pen(Color.FromArgb(148,69,60,38),side<=24?5:3.4f))
                using(var fill=new SolidBrush(Color.FromArgb(233,255,255,255))){
                    outline.LineJoin=LineJoin.Round;
                    g.DrawPolygon(outline,pointer);
                    g.FillPolygon(fill,pointer);
                }
            }
            Bitmap result=new Bitmap(side,side,PixelFormat.Format32bppArgb);
            for(int y=0;y<side;y++)for(int x=0;x<side;x++){
                int a=0,r=0,g=0,b=0;
                for(int j=0;j<samples;j++)for(int i=0;i<samples;i++){
                    Color c=source.GetPixel(x*samples+i,y*samples+j);
                    a+=c.A;r+=c.R*c.A;g+=c.G*c.A;b+=c.B*c.A;
                }
                if(a!=0)result.SetPixel(x,y,Color.FromArgb((a+32)/64,r/a,g/a,b/a));
            }
            return result;
        }
    }
    static byte[] Dib(Bitmap bmp){
        int n=bmp.Width,stride=(n+31)/32*4;
        byte[] mask=new byte[n*stride];
        using(var mem=new MemoryStream())using(var bw=new BinaryWriter(mem)){
            bw.Write(40);bw.Write(n);bw.Write(n*2);bw.Write((ushort)1);bw.Write((ushort)32);
            bw.Write(0);bw.Write(n*n*4);bw.Write(new byte[16]);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                var color=bmp.GetPixel(x,n-y-1);
                bw.Write(color.ToArgb());
                if(color.A==0)mask[y*stride+x/8]|=(byte)(128>>(x%8));
            }
            bw.Write(mask);
            return mem.ToArray();
        }
    }
    static void Main(string[] args){
        int[] sizes={16,20,24,32,40,48,64};
        var variants=new List<byte[]>();
        using(var output=new BinaryWriter(File.Create(args[0]))){
            output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)sizes.Length);
            int offset=6+sizes.Length*16;
            foreach(int size in sizes)using(var bmp=Draw(size)){
                byte[] data=Dib(bmp);
                output.Write((byte)size);output.Write((byte)size);output.Write((ushort)0);
                output.Write((ushort)1);output.Write((ushort)32);output.Write(data.Length);
                output.Write(offset);offset+=data.Length;variants.Add(data);
            }
            foreach(var data in variants)output.Write(data);
        }
    }
}
