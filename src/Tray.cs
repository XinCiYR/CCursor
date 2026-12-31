using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Own the icon's HWND/UID pair so the shell can report its exact screen
// rectangle, even when the user moves it into the overflow flyout.
internal sealed class Tray : IDisposable {
    internal const int Callback=0x8000+38;
    static readonly int Recreated=RegisterWindowMessageW("TaskbarCreated");
    const int Id=1;
    const int Close=0x10,Timer=0x113,Ready=0x8000+39,Idle=0x8000+40,Ack=0x8000+41;
    internal const string ClassName="CCursor.Tray.Host";
    internal const int Quit=10;
    delegate IntPtr WindowProc(IntPtr window,int message,IntPtr w,IntPtr l);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct WindowClass{
        public uint style;
        public WindowProc proc;
        public int classExtra,windowExtra;
        public IntPtr instance,icon,cursor,background,menu;
        public string name;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Event{
        public IntPtr window;
        public int message;
        public IntPtr w,l;
        public int time,x,y,reserved;
    }
    [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
    [DllImport("user32")] static extern IntPtr LoadImageW(IntPtr module,IntPtr id,int kind,int w,int h,int flags);
    [DllImport("user32")] static extern int GetSystemMetrics(int index);
    [DllImport("user32")] static extern ushort RegisterClassW(ref WindowClass wc);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool UnregisterClassW(string name,IntPtr module);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowExW(int ex,string cls,string caption,uint style,
        int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr param);
    [DllImport("user32")] static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32")] static extern IntPtr DefWindowProcW(IntPtr window,int message,IntPtr w,IntPtr l);
    [DllImport("user32")] static extern bool PeekMessageW(out Event e,IntPtr window,int min,int max,int remove);
    [DllImport("user32")] static extern uint MsgWaitForMultipleObjectsEx(int count,ref IntPtr process,uint timeout,uint mask,uint flags);
    [DllImport("user32")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32")] static extern IntPtr SendMessageTimeoutW(IntPtr hwnd,int msg,IntPtr w,IntPtr l,int flags,int ms,out IntPtr result);
    [DllImport("user32")] static extern IntPtr DispatchMessageW(ref Event e);
    [DllImport("user32")] static extern bool PostMessageW(IntPtr window,int message,IntPtr w,IntPtr l);
    [DllImport("user32")] static extern IntPtr SetTimer(IntPtr window,UIntPtr id,int ms,IntPtr proc);
    [DllImport("user32")] static extern bool KillTimer(IntPtr window,UIntPtr id);
    [StructLayout(LayoutKind.Sequential)]
    struct StartupInfo{
        public int size;
        public IntPtr reserved,desktop,title;
        public int x,y,w,h,cols,rows,fill,flags;
        public short show,bytes;
        public IntPtr extra,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Child{public IntPtr process,thread;public int pid,tid;}
    [DllImport("kernel32",CharSet=CharSet.Unicode)]
    static extern bool CreateProcessW(string app,System.Text.StringBuilder command,IntPtr procAttr,IntPtr threadAttr,
        bool inherit,int flags,IntPtr environment,string directory,ref StartupInfo info,out Child child);
    [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr process,out int code);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Data{
        public int size;
        public IntPtr owner;
        public int id,flags,message;
        public IntPtr icon;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string tip;
        public int state,stateMask;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string info;
        public int version;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string title;
        public int infoFlags;
        public Guid guid;
        public IntPtr balloon;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Identifier{public int size;public IntPtr owner;public int id;public Guid guid;}
    [StructLayout(LayoutKind.Sequential)]
    struct Rect{public int left,top,right,bottom;}
    [DllImport("shell32",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIconW(int action,ref Data data);
    [DllImport("shell32")] static extern int Shell_NotifyIconGetRect(ref Identifier id,out Rect bounds);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessageW(string name);

    Data data;
    static readonly int iconWidth=GetSystemMetrics(49),iconHeight=GetSystemMetrics(50);
    readonly IntPtr module=GetModuleHandleW(null);
    readonly WindowProc handler;
    IntPtr panel;
    Child child;
    bool quitting,retiring,preload;
    int outstanding;
    Event pending;
    internal Tray(){
        // The host keeps its HWND and icon ID across menu process lifetimes.
        handler=Receive;
        var wc=new WindowClass{proc=handler,instance=module,name=ClassName};
        var icon=LoadImageW(module,(IntPtr)32512,1,iconWidth,iconHeight,0x8000); // LR_SHARED
        if(icon==IntPtr.Zero || RegisterClassW(ref wc)==0)throw new InvalidOperationException(ClassName);
        var owner=CreateWindowExW(0x80,ClassName,App.Title,0x80000000,0,0,0,0,
            IntPtr.Zero,IntPtr.Zero,module,IntPtr.Zero);
        if(owner==IntPtr.Zero){
            UnregisterClassW(ClassName,module);
            throw new InvalidOperationException(ClassName);
        }
        data=new Data{size=Marshal.SizeOf(typeof(Data)),owner=owner,id=Id,flags=1|2|4|128,
            message=Callback,icon=icon,tip=Lang.Text("CCursor  ·  左键开关，右键设置，中键退出",
                "CCursor  ·  Left-click for the switch, right-click for settings, middle-click to quit"),version=4};
        Install();
    }
    void Install(){
        bool ok=Shell_NotifyIconW(0,ref data)||Shell_NotifyIconW(1,ref data);
        if(ok && Shell_NotifyIconW(4,ref data))KillTimer(data.owner,(UIntPtr)1);
        else SetTimer(data.owner,(UIntPtr)1,1000,IntPtr.Zero);
    }
    IntPtr Receive(IntPtr window,int message,IntPtr w,IntPtr l){
        if(message==Ready || message==Idle || message==Ack){
            int pid;
            if(child.pid==0 || GetWindowThreadProcessId(w,out pid)==0 || pid!=child.pid)return IntPtr.Zero;
            if(message==Ready){
                panel=w;
                if(quitting)PostMessageW(panel,Close,IntPtr.Zero,IntPtr.Zero);
                else Forward();
            }else if(w!=panel)return IntPtr.Zero;
            else if(message==Ack){
                if(outstanding>0)outstanding--;
            }else{
                // Serialize retirement with shell clicks. A request already
                // sent must be consumed first. Later requests wait for exit.
                if(outstanding!=0 || quitting)return IntPtr.Zero;
                retiring=true;
            }
            return (IntPtr)1;
        }
        if(message==Timer || (message==Recreated && Recreated!=0)){
            if(data.owner!=IntPtr.Zero)Install();
            return IntPtr.Zero;
        }
        if(message==Callback){
            int code=unchecked((int)l.ToInt64());
            if((code>>16)!=Id)return IntPtr.Zero;
            switch(code&0xffff){
                // Start loading on press, but only a selection opens a panel.
                // Hovering over the icon never starts another process.
                case 0x201:case 0x204:
                    if(child.process==IntPtr.Zero && !quitting)preload=true;
                    return IntPtr.Zero;
                case 0x208:message=Close;break;
                case 0x400:case 0x401:case 0x7b:break;
                default:return IntPtr.Zero;
            }
        }else if(message!=Close && message!=App.OpenMessage){
            return DefWindowProcW(window,message,w,l);
        }
        if(message==Close){
            quitting=true;
            if(panel!=IntPtr.Zero)PostMessageW(panel,Close,IntPtr.Zero,IntPtr.Zero);
        }else if(!quitting){
            pending=new Event{message=message,w=w,l=l};
            Forward();
        }
        return IntPtr.Zero;
    }
    void Forward(){
        if(retiring || panel==IntPtr.Zero || pending.message==0)return;
        AllowSetForegroundWindow(child.pid);
        if(PostMessageW(panel,pending.message,pending.w,pending.l)){
            outstanding++;
            pending=new Event();
        }
    }
    void StartPanel(){
        string exe=typeof(Tray).Assembly.Location;
        var command=new System.Text.StringBuilder("\""+exe+"\" --panel");
        var info=new StartupInfo{size=Marshal.SizeOf(typeof(StartupInfo))};
        if(!CreateProcessW(exe,command,IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,null,ref info,out child)){
            pending=new Event();
            return;
        }
        CloseHandle(child.thread);
        AllowSetForegroundWindow(child.pid);
    }
    internal void Run(bool open){
        if(open)pending=new Event{message=App.OpenMessage};
        for(;;){
            Event e;
            while(PeekMessageW(out e,IntPtr.Zero,0,0,1)){
                if(e.message==0x12)return;
                DispatchMessageW(ref e);
            }
            if(child.process==IntPtr.Zero){
                if(quitting)return;
                if(preload || pending.message!=0){
                    preload=false;
                    StartPanel();
                }
            }
            // Block on input and the optional child handle. No polling or
            // managed worker thread is needed after the menu disappears.
            int count=child.process==IntPtr.Zero?0:1;
            uint result=MsgWaitForMultipleObjectsEx(count,ref child.process,uint.MaxValue,0x4ff,4);
            if(result==uint.MaxValue)throw new InvalidOperationException(ClassName);
            if(count==0 || result!=0)continue;
            int code;
            bool quit=GetExitCodeProcess(child.process,out code) && code==Quit;
            CloseHandle(child.process);
            child=new Child();
            if(quit || quitting)return;
            if(panel==IntPtr.Zero)pending=new Event(); // failed startup, retry only on a new click
            panel=IntPtr.Zero;
            outstanding=0;
            retiring=false;
        }
    }
    internal static bool Attach(IntPtr host,IntPtr handle){
        IntPtr ok;
        return SendMessageTimeoutW(host,Ready,handle,IntPtr.Zero,2,3000,out ok)!=IntPtr.Zero && ok!=IntPtr.Zero;
    }
    internal static void Received(IntPtr host,IntPtr handle){
        PostMessageW(host,Ack,handle,IntPtr.Zero);
    }
    internal static bool TryRelease(IntPtr host,IntPtr handle){
        IntPtr ok;
        return SendMessageTimeoutW(host,Idle,handle,IntPtr.Zero,2,1000,out ok)==IntPtr.Zero || ok!=IntPtr.Zero;
    }
    internal static Rectangle Bounds(IntPtr host,Point? clicked){
        var id=new Identifier{size=Marshal.SizeOf(typeof(Identifier)),owner=host,id=Id};
        Rect rect;
        if(Shell_NotifyIconGetRect(ref id,out rect)==0 && rect.right>rect.left && rect.bottom>rect.top){
            var bounds=Rectangle.FromLTRB(rect.left,rect.top,rect.right,rect.bottom);
            // Explorer can collapse the overflow before delivering a click,
            // in which case the reported rectangle may be the chevron.
            if(!clicked.HasValue || bounds.Contains(clicked.Value)){
                // The shell may return a whole taskbar button including padding.
                int width=Math.Min(iconWidth,bounds.Width),height=Math.Min(iconHeight,bounds.Height);
                return new Rectangle(bounds.Left+(bounds.Width-width)/2,
                    bounds.Top+(bounds.Height-height)/2,width,height);
            }
        }
        if(!clicked.HasValue)return Rectangle.Empty;
        var p=clicked.Value;
        return new Rectangle(p.X-iconWidth/2,p.Y-iconHeight/2,iconWidth,iconHeight);
    }
    internal static void Dispatch(IntPtr host,HaloWindow panel,Message m){
        int code=unchecked((int)m.LParam.ToInt64());
        if((code>>16)!=Id)return;
        switch(code&0xffff){
            case 0x400: // NIN_SELECT
            case 0x401: // NIN_KEYSELECT
            case 0x7b:  // WM_CONTEXTMENU
                var p=new Point(unchecked((int)m.WParam.ToInt64()));
                bool keyboard=(code&0xffff)==0x401 || (p.X==-1 && p.Y==-1);
                panel.FromTray(Bounds(host,keyboard?(Point?)null:p),(code&0xffff)==0x7b,keyboard);
                break;
        }
    }
    public void Dispose(){
        if(child.process!=IntPtr.Zero)CloseHandle(child.process);
        KillTimer(data.owner,(UIntPtr)1);
        Shell_NotifyIconW(2,ref data);
        DestroyWindow(data.owner);
        UnregisterClassW(ClassName,module);
        GC.KeepAlive(handler);
    }
}
