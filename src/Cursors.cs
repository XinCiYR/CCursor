// CCursor native scheme. Build locally from this Windows user's own cursors.
// The tool only renders onto memory bitmaps. No screen capture or input hooks.
using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.ComponentModel;
using System.Security.Cryptography;

internal static class Cursors {
    // Windows user-scheme ordering. No remapping of other cursor roles.
    internal static readonly string[] Names = {
        "Arrow","Help","AppStarting","Wait","Crosshair","IBeam","NWPen","No","SizeNS",
        "SizeWE","SizeNWSE","SizeNESW","SizeAll","UpArrow","Hand","Pin","Person"
    };
    static readonly int[] IDs = {32512,32651,32650,32514,32515,32513,32631,32648,
        32645,32644,32642,32643,32646,32516,32649,32671,32672};
    internal sealed class Style {
        internal const int Yellow=0xFFF500;
        internal readonly int Diameter, Transparency, RGB, Red, Green, Blue;
        internal int Alpha {get{return ((100-Transparency)*255+50)/100;}}
        internal int Side {get{return Diameter<=88?96:128;}}
        internal int Center {get{return Side/2-3;}}
        internal Style(int diameter=82,int transparency=68,int rgb=Yellow){
            if(diameter<32 || diameter>120 || transparency<0 || transparency>100 ||
               rgb<0 || rgb>0xffffff)
                throw new ArgumentOutOfRangeException(Lang.Text("光圈参数超出范围。","Halo settings are out of range."));
            Diameter=diameter;Transparency=transparency;
            RGB=rgb;
            Red=rgb>>16;
            Green=(rgb>>8)&255;
            Blue=rgb&255;
        }
    }
    static readonly IntPtr Zero = IntPtr.Zero;
    internal static string FileName(int i) { return Names[i]+(Animated(i)?".ani":".cur"); }
    internal static bool Animated(int i) { return i==2 || i==3; }
    const int AnimationFrames=18;

    [StructLayout(LayoutKind.Sequential)]
    struct Icon { public int icon, x, y; public IntPtr mask, color; }
    [StructLayout(LayoutKind.Sequential)]
    struct Bitmap { public int type,w,h,stride; public ushort planes,depth; public IntPtr bits; }
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public int size,width,height;
        public ushort planes,depth;
        public int compression,bytes,ppmX,ppmY,used,important;
    }
    [DllImport("user32",SetLastError=true)] static extern IntPtr LoadCursorW(IntPtr module,IntPtr id);
    [DllImport("user32",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern IntPtr LoadImageW(IntPtr module,string name,int kind,int w,int h,int flags);
    [DllImport("user32",SetLastError=true)] static extern bool GetIconInfo(IntPtr h,out Icon info);
    [DllImport("user32",SetLastError=true)] static extern bool DestroyCursor(IntPtr h);
    [DllImport("user32",SetLastError=true)] static extern bool SetSystemCursor(IntPtr cursor,uint role);
    [DllImport("user32",SetLastError=true)]
    static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr cursor,int w,int h,int frame,IntPtr brush,int flags);
    [DllImport("gdi32",SetLastError=true)] static extern int GetObjectW(IntPtr h,int size,out Bitmap meta);
    [DllImport("gdi32",SetLastError=true)] static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32",SetLastError=true)] static extern IntPtr CreateDIBSection(IntPtr dc,ref Header desc,int usage,out IntPtr bits,IntPtr file,int offset);
    [DllImport("gdi32",SetLastError=true)] static extern IntPtr SelectObject(IntPtr dc,IntPtr h);
    [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32")] static extern bool GdiFlush();
    [DllImport("gdi32")] static extern int GetBitmapBits(IntPtr h,int size,byte[] data);

    static void Require(bool ok,string api) {
        if(!ok) throw new Win32Exception(Marshal.GetLastWin32Error(),api);
    }
    static Bitmap Meta(IntPtr bmp) {
        Bitmap b;
        Require(GetObjectW(bmp,Marshal.SizeOf(typeof(Bitmap)),out b)!=0,"GetObjectW");
        return b;
    }
    internal static string Digest(byte[] bytes) {
        using(var sha=new SHA256CryptoServiceProvider()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }
    internal static IntPtr Shared(int i) {
        IntPtr c=LoadCursorW(Zero,(IntPtr)IDs[i]);
        Require(c!=Zero,"LoadCursorW "+Names[i]);
        return c;
    }
    static void DisposeInfo(Icon info) {
        if(info.color!=Zero) DeleteObject(info.color);
        if(info.mask!=Zero) DeleteObject(info.mask);
    }
    // Each GetIconInfo call allocates new bitmaps; shared HCURSORs are borrowed.
    static string Describe(IntPtr cursor) {
        Icon info;
        Require(GetIconInfo(cursor,out info),"GetIconInfo");
        try {
            using(var buffer=new MemoryStream()) {
                string size="";
                foreach(IntPtr h in new[]{info.mask,info.color}) {
                    if(h==Zero) continue;
                    Bitmap meta=Meta(h);
                    byte[] bits=new byte[checked(meta.stride*meta.h)];
                    Require(GetBitmapBits(h,bits.Length,bits)==bits.Length,"GetBitmapBits");
                    buffer.Write(bits,0,bits.Length);
                    size+=meta.w+"x"+meta.h+"/"+meta.depth+" ";
                }
                return size+"hot="+info.x+","+info.y+" "+Digest(buffer.ToArray());
            }
        } finally {DisposeInfo(info);}
    }
    static bool Centered(Icon info, Bitmap b,Style style) {
        int Side=style.Side,Center=style.Center;
        // A shared handle may expose the nominal image (48 px at 150%) even
        // when Windows presents the 96 px hardware pointer. Check the ratio.
        return b.w==b.h && b.w>=32 && b.w<=256 &&
            Math.Abs(info.x*Side-Center*b.w)<=Side/2 &&
            Math.Abs(info.y*Side-Center*b.h)<=Side/2;
    }
    internal static void RefreshPerson(string folder,Style style) {
        int Side=style.Side;
        int i=Array.IndexOf(Names,"Person");
        Icon info;
        Require(GetIconInfo(Shared(i),out info),"GetIconInfo");
        try{ if(info.color!=Zero && Centered(info,Meta(info.color),style))return; }
        finally {DisposeInfo(info);}
        // Some shell builds keep the default Person bitmap after SPI_SETCURSORS.
        // Hand over a fresh non-shared image. Restoring the saved scheme reloads it.
        IntPtr handle=LoadImageW(Zero,Path.Combine(folder,FileName(i)),2,Side,Side,0x10);
        Require(handle!=Zero,"LoadImageW Person");
        Require(SetSystemCursor(handle,(uint)IDs[i]),"SetSystemCursor Person");
    }

    // Render against two opaque colors to recover premultiplied coverage for
    // both alpha cursors and old monochrome AND/XOR cursors.
    // One drawing surface per role, including all frames of an animation.
    sealed class Surface : IDisposable {
        readonly int width,height;
        readonly IntPtr dc,dib,old,bits;
        internal Surface(int w,int h){
            width=w;height=h;
            Header hdr=new Header {size=40,width=w,height=-h,planes=1,depth=32};
            dc=CreateCompatibleDC(Zero);
            Require(dc!=Zero,"CreateCompatibleDC");
            try{
                dib=CreateDIBSection(dc,ref hdr,0,out bits,Zero,0);
                Require(dib!=Zero && bits!=Zero,"CreateDIBSection");
                old=SelectObject(dc,dib);
                Require(old!=Zero,"SelectObject");
            }catch{Dispose();throw;}
        }
        internal void Render(IntPtr cursor,int frame,byte bg,byte[] data){
            for(int j=0;j<data.Length;j+=4) {
                data[j]=data[j+1]=data[j+2]=bg;data[j+3]=255;
            }
            Marshal.Copy(data,0,bits,data.Length);
            Require(DrawIconEx(dc,0,0,cursor,width,height,frame,Zero,0x13),"DrawIconEx");
            GdiFlush();
            Marshal.Copy(bits,data,0,data.Length);
        }
        public void Dispose(){
            if(old!=Zero) SelectObject(dc,old);
            DeleteDC(dc);
            if(dib!=Zero) DeleteObject(dib);
        }
    }
    static int Round(double n) {return (int)Math.Floor(n+0.5);}
    static bool NearStroke(byte[] data,int black,int white,int x,int y,int w,int h) {
        for(int j=Math.Max(0,y-1);j<=Math.Min(h-1,y+1);j++)
            for(int i=Math.Max(0,x-1);i<=Math.Min(w-1,x+1);i++) {
                int s=4*(j*w+i);
                if(data[white+s]-data[black+s]<128)return true;
            }
        return false;
    }
    static int PixelBytes(int side){return side*side*4+side*side/8;}
    // Write straight into the final CUR, ANI or RT_CURSOR buffer. All frames
    // borrow the original foreground data without copying the two matte images.
    static void Frame(byte[] source,ref int offset,Style style,BinaryWriter bw,byte[] result,bool preview) {
        int Side=style.Side,Center=style.Center;
        if(source.Length-offset<4)throw new EndOfStreamException();
        int w=source[offset++],h=source[offset++],hx=source[offset++],hy=source[offset++];
        int ox=Center-hx,oy=Center-hy;
        if(w<1 || h<1 || hx>=w || hy>=h || ox<0 || oy<0 || ox+w>Side || oy+h>Side)
            throw new InvalidDataException(Lang.Text("指针缓存尺寸异常。","Invalid cached cursor dimensions."));
        int bytes=w*h*4,black=offset,white=offset+bytes;
        if(source.Length-offset<2*bytes)throw new EndOfStreamException();
        offset+=2*bytes;
        bool contrast=false;
        for(int i=0;i<bytes;i+=4)if(source[white+i]<source[black+i]){contrast=true;break;}

        int pixels=PixelBytes(Side);
        if(!preview){
            bw.Write((ushort)0);bw.Write((ushort)2);bw.Write((ushort)1);
            bw.Write((byte)Side);bw.Write((byte)Side);bw.Write((ushort)0);
        }
        bw.Write((ushort)Center);bw.Write((ushort)Center);
        if(!preview){bw.Write(40+pixels);bw.Write(22);}
        bw.Write(40);bw.Write(Side);bw.Write(Side*2);
        bw.Write((ushort)1);bw.Write((ushort)32);bw.Write(0);bw.Write(pixels);
        bw.BaseStream.Position+=16;
        int color=(int)bw.BaseStream.Position,mask=color+Side*Side*4;
        bw.BaseStream.Position+=pixels;
        int inner=style.Diameter-2,outer=style.Diameter+2;
        inner*=inner;outer*=outer;
        int opacity=style.Alpha;
        for(int y=0;y<Side;y++) for(int x=0;x<Side;x++){
            int dx=x-Center,dy=y-Center;
            int distance=4*(dx*dx+dy*dy);
            int alpha=opacity;
            if(distance>=outer)alpha=0;
            else if(distance>inner){
                // Only the two-pixel edge needs the smooth transition.
                double t=(Math.Sqrt(distance)-style.Diameter+2)/4;
                alpha=Round(opacity*(1-t*t*(3-2*t)));
            }
            int p=(Side-1-y)*Side+x;
            bool inside=x>=ox && x<ox+w && y>=oy && y<oy+h;
            bool stroke=contrast && NearStroke(source,black,white,x-ox,y-oy,w,h);
            int s=inside?((y-oy)*w+x-ox)*4:0;
            // Fully transparent foreground pixels leave the halo untouched.
            if(!stroke && (!inside || (source[white+s]==255 && source[black+s]==0 &&
                source[black+s+1]==0 && source[black+s+2]==0))){
                if(alpha==0){result[mask+p/8]|=(byte)(128>>(x%8));continue;}
                result[color+4*p]=(byte)style.Blue;
                result[color+4*p+1]=(byte)style.Green;
                result[color+4*p+2]=(byte)style.Red;
                result[color+4*p+3]=(byte)alpha;
                continue;
            }
            double b=style.Blue*alpha/255.0,g=style.Green*alpha/255.0,r=style.Red*alpha/255.0,a=alpha;
            if(stroke){
                b=24;g=23;r=22;a=240;
            }
            if(inside) {
                int tr=source[white+s]-source[black+s];
                s+=black;
                if(tr<0) { b=g=r=a=255; } // XOR: white core with a dark keyline
                else {
                    b=source[s]+b*tr/255;g=source[s+1]+g*tr/255;r=source[s+2]+r*tr/255;
                    a=255-tr+a*tr/255;
                }
            }
            if(Round(a)==0) {result[mask+p/8]|=(byte)(128>>(x%8));continue;}
            // On disk CUR stores straight alpha. USER32 premultiplies on load.
            result[color+4*p]=(byte)Math.Min(255,Round(b*255/a));
            result[color+4*p+1]=(byte)Math.Min(255,Round(g*255/a));
            result[color+4*p+2]=(byte)Math.Min(255,Round(r*255/a));
            result[color+4*p+3]=(byte)Round(a);
        }
    }
    static void FourCC(BinaryWriter bw,string tag){bw.Write(Encoding.ASCII.GetBytes(tag));}
    // Index the immutable cache once. Each worker renders directly from its
    // own offset, without retaining a complete set of 17 output files.
    internal static int[] Index(byte[] source){
        var starts=new int[Names.Length];
        int offset=0;
        for(int i=0;i<starts.Length;i++){
            starts[i]=offset++; // animation rate
            for(int n=0;n<(Animated(i)?AnimationFrames:1);n++){
                if(source.Length-offset<4)throw new EndOfStreamException();
                int length=4+source[offset]*source[offset+1]*8;
                if(source.Length-offset<length)throw new EndOfStreamException();
                offset+=length;
            }
        }
        if(offset!=source.Length)throw new InvalidDataException(Lang.Text("指针缓存异常。","Invalid cursor cache."));
        return starts;
    }
    internal static byte[] BuildRole(byte[] source,int offset,Style style,int role,byte[] result){
        bool animated=Animated(role);
        if(offset>=source.Length)throw new EndOfStreamException();
        int rate=source[offset++],frameSize=62+PixelBytes(style.Side);
        const int frames=AnimationFrames;
        int length=animated?68+frames*(8+frameSize):frameSize;
        if(result==null || result.Length!=length)result=new byte[length];
        else Array.Clear(result,0,length);
        using(var bw=new BinaryWriter(new MemoryStream(result))){
            if(animated){
                FourCC(bw,"RIFF");bw.Write(result.Length-8);FourCC(bw,"ACON");
                FourCC(bw,"anih");bw.Write(36);bw.Write(36);
                bw.Write(frames);bw.Write(frames);
                bw.Write(0);bw.Write(0);bw.Write(32);bw.Write(1);bw.Write(rate);bw.Write(1);
                FourCC(bw,"LIST");bw.Write(result.Length-64);FourCC(bw,"fram");
            }
            for(int n=0;n<(animated?frames:1);n++){
                if(animated){FourCC(bw,"icon");bw.Write(frameSize);}
                Frame(source,ref offset,style,bw,result,false);
            }
        }
        return result;
    }
    // Snapshot each foreground once, before applying the scheme. Rendering new
    // sizes from the live highlighted cursor would compound the halo on every edit.
    internal static byte[] Capture(bool arrowOnly=false) {
        int roles=arrowOnly?1:Names.Length;
        int frames=arrowOnly?1:roles+2*(AnimationFrames-1);
        using(var mem=new MemoryStream(roles+frames*(4+48*48*8)))using(var output=new BinaryWriter(mem)){
        for(int i=0;i<roles;i++){
            IntPtr c=Shared(i);
            Icon info;
            Require(GetIconInfo(c,out info),"GetIconInfo "+Names[i]);
            try {
                Bitmap b=Meta(info.color==Zero?info.mask:info.color);
                int w=b.w,h=(info.color==Zero?b.h/2:b.h);
                if(i==0 && info.color!=Zero && (Centered(info,b,new Style()) || Centered(info,b,new Style(120))))
                    throw new InvalidOperationException(Lang.Text("请先恢复原指针再生成光圈。","Restore the original cursors before generating the halo."));
                double ratio=Math.Min(1,48.0/Math.Max(w,h));
                w=Round(w*ratio);h=Round(h*ratio);
                int hx=Round(info.x*ratio),hy=Round(info.y*ratio);
                if(w<1 || h<1 || hx<0 || hy<0 || hx>=w || hy>=h || hx>45 || hy>45)
                    throw new InvalidDataException(Lang.Text("指针热点不兼容 ","Incompatible cursor hotspot for ")+Names[i]);
                int count=1,rate=0;
                if(Animated(i)){
                    string source=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        "Cursors",i==2?"aero_working.ani":"aero_busy.ani");
                    byte[] ani;
                    using(var input=new BinaryReader(File.OpenRead(source)))ani=input.ReadBytes(56);
                    if(ani.Length<56 || Encoding.ASCII.GetString(ani,8,8)!="ACONanih")throw new InvalidDataException(source);
                    count=BitConverter.ToInt32(ani,24);rate=BitConverter.ToInt32(ani,48);
                    if(count!=AnimationFrames || rate<=0 || rate>255 || BitConverter.ToInt32(ani,28)!=count ||
                        BitConverter.ToInt32(ani,52)!=1) throw new InvalidDataException(source);
                }
                output.Write((byte)rate);
                using(var surface=new Surface(w,h)){
                    var pixels=new byte[w*h*4];
                    for(int step=0;step<count;step++){
                        output.Write((byte)w);output.Write((byte)h);output.Write((byte)hx);output.Write((byte)hy);
                        surface.Render(c,step,0,pixels);output.Write(pixels);
                        surface.Render(c,step,255,pixels);output.Write(pixels);
                    }
                }
            } finally { DisposeInfo(info); }
        }
        return mem.Length==mem.Capacity?mem.GetBuffer():mem.ToArray();
        }
    }
    // RT_CURSOR starts with two hotspot words followed by the CUR's DIB.
    // This cursor is private to the panel. No SPI or registry writes on drag.
    [DllImport("user32",SetLastError=true)]
    static extern IntPtr CreateIconFromResourceEx(byte[] bits,int size,bool icon,uint version,int w,int h,uint flags);
    internal static IntPtr Preview(byte[] source,Style style,ref byte[] data){
        int length=44+PixelBytes(style.Side);
        if(data==null || data.Length<length)data=new byte[length];
        else Array.Clear(data,0,length);
        int offset=1;
        using(var bw=new BinaryWriter(new MemoryStream(data)))
            Frame(source,ref offset,style,bw,data,true);
        IntPtr cursor=CreateIconFromResourceEx(data,length,false,0x30000,style.Side,style.Side,0);
        Require(cursor!=Zero,"CreateIconFromResourceEx");
        return cursor;
    }
    internal static void ReleasePreview(IntPtr handle){if(handle!=Zero)DestroyCursor(handle);}
    internal sealed class Samples {
        internal byte[] Dark,Light;
        internal void Resize(int bytes){
            if(Dark!=null && Dark.Length==bytes)return;
            Dark=new byte[bytes];
            Light=new byte[bytes];
        }
    }
    internal static void Validate(string folder,bool live,Style style) {
        var pixels=new Samples();
        for(int i=0;i<Names.Length;i++)ValidateRole(folder,live,style,i,pixels);
    }
    internal static void ValidateRole(string folder,bool live,Style style,int i,Samples pixels){
        int Side=style.Side;
        string path=Path.Combine(folder,FileName(i));
        IntPtr file=LoadImageW(Zero,path,2,Side,Side,0x10);
        Require(file!=Zero,"LoadImageW "+Names[i]);
        try {
            IntPtr c=live?Shared(i):file;
            Icon info;
            Require(GetIconInfo(c,out info),"GetIconInfo "+Names[i]);
            try {
                Bitmap b=Meta(info.color);
                if(!Centered(info,b,style) || (!live && b.w!=Side))
                    throw new InvalidDataException(Names[i]+" "+Describe(c));
                using(var surface=new Surface(b.w,b.h)){
                    pixels.Resize(b.w*b.h*4);
                    byte[] dark=pixels.Dark,light=pixels.Light;
                    surface.Render(c,0,0,dark);
                    surface.Render(c,0,255,light);
                    // Sample around the hotspot so a foreground stroke cannot
                    // hide the test pixel on a small circle or a crosshair.
                    int alpha=style.Alpha;
                    int[] expected={Round(alpha*style.Blue/255.0),Round(alpha*style.Green/255.0),
                                    Round(alpha*style.Red/255.0)};
                    int matches=0;
                    for(int band=1;band<=5 && matches<2;band++)
                    for(int n=0;n<16;n++){
                        double r=0.08*band*style.Diameter*b.w/Side;
                        int x=info.x+Round(r*Math.Cos(n*Math.PI/8));
                        int y=info.y+Round(r*Math.Sin(n*Math.PI/8));
                        int p=(y*b.w+x)*4;
                        bool match=true;
                        for(int k=0;k<3;k++)
                            if(Math.Abs(dark[p+k]-expected[k])>3 ||
                               Math.Abs(light[p+k]-(255-alpha+expected[k]))>3)match=false;
                        if(match)matches++;
                    }
                    if(matches<2)throw new InvalidDataException(Names[i]+Lang.Text(" 光圈校验失败。"," failed halo verification."));
                    if(Animated(i)){
                        var frames=new HashSet<string>();
                        using(var sha=new SHA256CryptoServiceProvider()){
                            for(int n=0;n<AnimationFrames;n++){
                                if(n>0)surface.Render(c,n,0,dark);
                                frames.Add(Convert.ToBase64String(sha.ComputeHash(dark)));
                            }
                        }
                        if(frames.Count!=AnimationFrames)throw new InvalidDataException(Lang.Text("加载动画帧数异常 ","Unexpected animation frame count for ")+Names[i]+" "+frames.Count);
                    }
                }
            } finally{DisposeInfo(info);}
        } finally{DestroyCursor(file);}
    }
}
