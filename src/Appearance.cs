using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class Appearance {
    internal readonly Color Ink,Accent,Track,Surface,Rule,Knob;
    readonly Color glassTint;
    internal readonly bool Dark,Glass;
    const string Personalize=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    [StructLayout(LayoutKind.Sequential)]
    struct Margins {public int left,right,top,bottom;}
    [DllImport("dwmapi")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Margins margins);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int length);
    static bool Attribute(IntPtr hwnd,int key,int value){return DwmSetWindowAttribute(hwnd,key,ref value,4)==0;}
    static Color SystemAccent(bool dark){
        // Explorer stores AccentLight2 and AccentDark1 as RGBX entries 1 and 4.
        // Avoid loading the WinRT UI stack for a single color on common desktops.
        try{
            var palette=Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent",
                "AccentPalette",null) as byte[];
            int i=dark?4:16;
            if(palette!=null && palette.Length==32)
                return Color.FromArgb(palette[i],palette[i+1],palette[i+2]);
        }catch(System.Security.SecurityException){}
        catch(UnauthorizedAccessException){}
        catch(System.IO.IOException){}
        // Fall back to the system API for missing or unfamiliar palette layouts.
        try{
            Type t=Type.GetType("Windows.UI.ViewManagement.UISettings, Windows.UI, ContentType=WindowsRuntime",true);
            var get=t.GetMethod("GetColorValue");
            object which=Enum.Parse(get.GetParameters()[0].ParameterType,dark?"AccentLight2":"AccentDark1");
            object c=get.Invoke(Activator.CreateInstance(t),new[]{which});
            Func<string,byte> channel=k=>(byte)c.GetType().GetProperty(k).GetValue(c,null);
            return Color.FromArgb(channel("R"),channel("G"),channel("B"));
        }catch(Exception){return SystemColors.Highlight;}
    }
    internal Appearance(IntPtr hwnd){
        bool contrast=SystemInformation.HighContrast;
        Dark=Convert.ToInt32(Registry.GetValue(Personalize,"SystemUsesLightTheme",
              Registry.GetValue(Personalize,"AppsUseLightTheme",1)))==0;
        Attribute(hwnd,20,Dark?1:0); // immersive dark mode
        Attribute(hwnd,33,2); // native rounded corners
        var margins=new Margins{left=-1,right=-1,top=-1,bottom=-1};
        // DWM's opaque fallback for a transient backdrop is brighter than the
        // notification flyout. Match the shell's solid fill when effects are off.
        bool effects=Convert.ToInt32(Registry.GetValue(Personalize,"EnableTransparency",1))!=0;
        Glass=effects && !contrast && Attribute(hwnd,38,3) && DwmExtendFrameIntoClientArea(hwnd,ref margins)==0;
        if(!Glass){
            Attribute(hwnd,38,1);
            margins=new Margins();
            DwmExtendFrameIntoClientArea(hwnd,ref margins);
        }
        Surface=contrast?SystemColors.Window:Dark?Color.FromArgb(44,44,44):Color.FromArgb(249,249,249);
        // DWM supplies the blur but leaves a bare Win32 popup gray. Tint the
        // backdrop toward the shell flyout surface, including child windows.
        glassTint=Color.FromArgb(220,Dark?Color.FromArgb(37,37,37):Color.White);
        Accent=contrast?SystemColors.Highlight:SystemAccent(Dark);
        Ink=contrast?SystemColors.WindowText:Dark?Color.FromArgb(245,245,245):Color.FromArgb(26,26,26);
        Track=contrast?Ink:Color.FromArgb(Dark?138:116,Ink);
        Rule=contrast?Ink:Color.FromArgb(Dark?24:21,Ink);
        Knob=contrast?SystemColors.HighlightText:Dark?Color.FromArgb(30,30,30):Color.White;
    }
    // Normal GDI background painting overwrites the glass. Transfer a complete
    // premultiplied surface, preserving transparent pixels for the compositor.
    [StructLayout(LayoutKind.Sequential)]
    struct Header{
        public int size,width,height;
        public ushort planes,depth;
        public int compression,bytes,ppmX,ppmY,used,important;
    }
    [DllImport("gdi32")]
    static extern int SetDIBitsToDevice(IntPtr dc,int x,int y,int w,int h,int sx,int sy,int start,int lines,IntPtr bits,ref Header header,int usage);
    internal void Paint(Graphics output,Size size,Action<Graphics> draw){
        if(size.Width==0 || size.Height==0)return;
        if(!Glass){
            output.Clear(Surface);
            draw(output);
            return;
        }
        using(var bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb)){
            using(var g=Graphics.FromImage(bitmap)){
                g.Clear(glassTint);
                draw(g);
            }
            Header header=new Header{size=40,width=size.Width,height=-size.Height,planes=1,depth=32};
            var data=bitmap.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.ReadOnly,bitmap.PixelFormat);
            try{
                IntPtr dc=output.GetHdc();
                try{SetDIBitsToDevice(dc,0,0,size.Width,size.Height,0,0,0,size.Height,data.Scan0,ref header,0);}
                finally{output.ReleaseHdc(dc);}
            }finally{bitmap.UnlockBits(data);}
        }
    }
}
