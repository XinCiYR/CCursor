using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;


[assembly: AssemblyTitle("CCursor")]
[assembly: AssemblyProduct("CCursor")]
[assembly: AssemblyVersion("1.10.0.0")]

internal static class App {
    internal static readonly string Title=Lang.Text("CCursor · 鼠标光圈","CCursor · Cursor halo");
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowW(string cls,string title);
    [DllImport("user32")] static extern bool PostMessageW(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
    internal const int OpenMessage=0x8000+37;
    internal static byte[] Recovery(){
        using(var file=typeof(App).Assembly.GetManifestResourceStream("CCursor.Restore")){
            var data=new byte[checked((int)file.Length)];
            for(int pos=0;pos<data.Length;){
                int read=file.Read(data,pos,data.Length-pos);
                if(read==0)throw new EndOfStreamException();
                pos+=read;
            }
            return data;
        }
    }
    // Use the signed-in user's startup list. Windows owns the enabled/disabled
    // state in Startup Apps. Don't touch its approval records or another entry.
    static void Startup(bool remove){
        const string name="CCursor";
        const string path=@"Software\Microsoft\Windows\CurrentVersion\Run";
        string command="\""+typeof(App).Assembly.Location+"\" --tray";
        using(var user=RegistryKey.OpenBaseKey(RegistryHive.CurrentUser,RegistryView.Registry64))
        using(var run=remove?user.OpenSubKey(path,true):user.CreateSubKey(path)){
            if(run==null)return;
            object old=run.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            bool ours=String.Equals(old as string,command,StringComparison.OrdinalIgnoreCase);
            if(remove){
                if(ours)run.DeleteValue(name,false);
            }else if(old==null){
                run.SetValue(name,command,RegistryValueKind.String);
            }
        }
    }
    [STAThread]
    static int Main(string[] args){
        try{
            if(args.Length>1)return 3;
            bool background=args.Length==1 && args[0]=="--tray";
            if(args.Length==1 && !background){
                if(args[0]=="--panel"){
                    var host=FindWindowW(Tray.ClassName,null);
                    return host==IntPtr.Zero?3:RunMenu(host);
                }
                if(args[0]=="--remove-startup"){Startup(true);return 0;}
                if(args[0]!="--toggle")return 3;
                Scheme.Change(null,null,Recovery);
                return 0;
            }
            bool first;
            using(var mutex=new Mutex(true,@"Local\Ccursor.Tray.1",out first)){
                if(!first){
                    if(background)return 0;
                    var window=FindWindowW(Tray.ClassName,null);
                    if(window!=IntPtr.Zero)PostMessageW(window,OpenMessage,IntPtr.Zero,IntPtr.Zero);
                    return 0;
                }
                using(var tray=new Tray()){
                    if(!background){
                        try{Startup(false);}
                        catch(UnauthorizedAccessException){}
                        catch(System.Security.SecurityException){}
                        catch(IOException){}
                    }
                    tray.Run(!background);
                }
            }
            return 0;
        }catch(Exception error){
            if(args.Length!=0)Console.Error.WriteLine(error);
            else ReportError(error);
            return 1;
        }
    }
    // Keep WinForms and GDI+ out of the sign-in path until the first click.
    static void ReportError(Exception error){
        MessageBox.Show(error.Message,"CCursor",MessageBoxButtons.OK,MessageBoxIcon.Error);
    }
    static int RunMenu(IntPtr host){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using(var panel=new HaloWindow()){
            if(!panel.Connect(host))return 3;
            panel.FormClosed+=delegate{Application.ExitThread();};
            Application.Run();
            return panel.Released?0:Tray.Quit;
        }
    }
}

internal sealed class HaloWindow : Form {
    IntPtr host;
    internal bool Released {get;private set;}
    readonly System.Windows.Forms.Timer releaseTimer=new System.Windows.Forms.Timer{Interval=3000};
    internal bool Connect(IntPtr owner){
        host=owner;
        releaseTimer.Tick+=delegate{
            releaseTimer.Stop();
            if(Visible || opening || busy || details!=null)return;
            if(!Tray.TryRelease(host,Handle)){
                ScheduleRelease();
                return;
            }
            Released=true;
            Close();
        };
        if(!Tray.Attach(host,Handle))return false;
        // A button press may be cancelled without a subsequent selection.
        ScheduleRelease();
        return true;
    }
    void ScheduleRelease(){
        releaseTimer.Stop();
        if(host!=IntPtr.Zero && !Visible && details==null && !busy && !closeAfterSave &&
           !Disposing && !IsDisposed && !Released)
            releaseTimer.Start();
    }
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        if(host!=IntPtr.Zero)Tray.Attach(host,Handle);
    }
    [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr hwnd);
    readonly HaloControl power=new HaloControl(2);
    HaloControl size,trans,hue;
    MenuAction[] actions=new MenuAction[0];
    ToolTip hints;
    bool settings;
    Details details;
    HaloControl[] sliders=new HaloControl[0];
    static readonly Cursors.Style Defaults=new Cursors.Style();
    readonly System.Windows.Forms.Timer leaveTimer=new System.Windows.Forms.Timer{Interval=50};
    Rectangle launchIcon;
    Point? keyboardPointer;
    bool entered;
    int opened,lastInside;
    // Child controls receive their own mouse leave events. Check the whole
    // popup so crossing a slider or its tooltip doesn't dismiss the panel.
    void CheckPointer(Point p,int now){
        if(!Visible || opening || Dragging || power.Capture || Array.Exists(actions,a=>a.Capture)){
            lastInside=now;
            return;
        }
        if(keyboardPointer.HasValue && keyboardPointer.Value==p){lastInside=now;return;}
        keyboardPointer=null;
        if(Bounds.Contains(p)){entered=true;lastInside=now;return;}
        if(!entered && launchIcon.Contains(p)){lastInside=now;return;}
        int grace=launchIcon.IsEmpty?1600:300;
        if(!entered && unchecked((uint)(now-opened))<grace)return;
        if(unchecked((uint)(now-lastInside))>=160)Hide();
    }
    void ArmDismiss(Rectangle icon){
        launchIcon=icon;
        if(!icon.IsEmpty)launchIcon.Inflate(Px(9),Px(9));
        entered=false;
        opened=lastInside=Environment.TickCount;
        leaveTimer.Start();
    }
    bool Dragging {get{return sliders.Length!=0 && (size.Dragging || trans.Dragging || hue.Dragging);}}
    Cursors.Style Selection {get{return new Cursors.Style(size.Value,trans.Value,hue.Value);}}
    bool busy,opening,closeAfterSave;
    Cursors.Style queued;
    bool togglePending;
    int dismissed=Environment.TickCount-1000;
    float scale;
    Appearance theme;
    bool themeDirty=true;
    byte[] arrow,previewBuffer;
    IntPtr preview;
    int previewSize=-1,previewTrans=-1,previewRgb=-1;
    [DllImport("user32")] static extern IntPtr SetCursor(IntPtr cursor);
    [DllImport("user32")] static extern IntPtr GetCursor();
    internal bool ShowPreview(){
        if(preview==IntPtr.Zero)return false;
        SetCursor(preview);
        return true;
    }
    void Preview(){
        if(!Dragging){
            if(!busy || power.Value==0)ClearPreview();
            return;
        }
        if(arrow==null || (previewSize==size.Value && previewTrans==trans.Value && previewRgb==hue.Value))return;
        try{
            var next=Cursors.Preview(arrow,Selection,ref previewBuffer);
            IntPtr old=preview;
            preview=next;
            previewSize=size.Value;
            previewTrans=trans.Value;
            previewRgb=hue.Value;
            ShowPreview();
            Cursors.ReleasePreview(old);
        }catch(Exception){ClearPreview();}
    }
    void ClearPreview(){
        previewBuffer=null;
        if(preview==IntPtr.Zero)return;
        if(GetCursor()==preview)SetCursor(Cursors.Shared(0));
        Cursors.ReleasePreview(preview);
        preview=IntPtr.Zero;
        previewSize=-1;
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            releaseTimer.Dispose();
            if(details!=null)details.Dispose();
            leaveTimer.Dispose();ClearPreview();if(hints!=null)hints.Dispose();
        }
        base.Dispose(disposing);
    }
    internal HaloWindow(){
        Text=App.Title;
        leaveTimer.Tick+=delegate{CheckPointer(Cursor.Position,Environment.TickCount);};
        ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        SetStyle(ControlStyles.Opaque,true);
        power.Commit+=Apply;
        power.Preview+=Preview;
        power.MouseEnter+=delegate{entered=true;};
        Controls.Add(power);
        SetScale(GetDpiForWindow(Handle));
    }
    // The switch can be used without allocating any settings widgets or hints.
    void CreateSettings(){
        size=new HaloControl(0);
        trans=new HaloControl(1);
        hue=new HaloControl(3);
        sliders=new[]{size,trans,hue};
        actions=new MenuAction[MenuAction.Quit+1];
        hints=new ToolTip{InitialDelay=340,ReshowDelay=80,AutoPopDelay=5500};
        foreach(var row in sliders){
            row.Visible=false;
            row.Commit+=Apply;
            row.Preview+=Preview;
            row.MouseEnter+=delegate{entered=true;};
            Controls.Add(row);
        }
        for(int i=0;i<actions.Length;i++){
            var action=actions[i]=new MenuAction(i,hints);
            action.Visible=false;
            if(action.IsReset)sliders[i].ResetButton=action;
            action.Click+=ActionClicked;
            action.MouseEnter+=delegate{entered=true;};
            Controls.Add(action);
        }
    }
    protected override CreateParams CreateParams{
        get{
            var cp=base.CreateParams;
            cp.ExStyle|=0x80; // Tool window: no taskbar button or Alt+Tab entry.
            return cp;
        }
    }
    int Px(int n){return (int)Math.Round(n*scale);}
    void SetScale(uint dpi){
        scale=dpi/96f;
        SuspendLayout();
        ClientSize=settings?new Size(Px(174),Px(148)):new Size(Px(58),Px(36));
        power.Visible=!settings;
        if(!settings)power.Bounds=ClientRectangle;
        for(int i=0;i<sliders.Length;i++){
            var row=sliders[i];
            row.Visible=row.ResetButton.Visible=settings;
            if(!settings)continue;
            int y=Px(2+i*36);
            row.ResetButton.Bounds=new Rectangle(0,y,Px(35),Px(36));
            row.Bounds=new Rectangle(Px(35),y,Width-Px(35),Px(36));
        }
        for(int i=MenuAction.About;i<actions.Length;i++){
            var item=actions[i];
            item.Visible=settings;
            if(!settings)continue;
            int x=7+(i-MenuAction.About)*40;
            item.Bounds=new Rectangle(Px(x),Px(112),Px(x+40)-Px(x),Px(36));
        }
        ResumeLayout();
        Invalidate(true);
    }
    void UpdateTheme(){
        if(themeDirty){
            theme=new Appearance(Handle);
            themeDirty=false;
        }
        power.SetTheme(theme);
        foreach(var row in sliders)row.SetTheme(theme);
        foreach(var item in actions)item.Theme=theme;
        Invalidate(true);
    }
    void ActionClicked(object sender,EventArgs e){
        var item=(MenuAction)sender;
        if(item.Index==MenuAction.Quit){Close();return;}
        if(item.IsReset){
            var row=sliders[item.Index];
            int value=row==size?Defaults.Diameter:row==trans?Defaults.Transparency:Defaults.RGB;
            if(row.Value!=value){
                row.Reset(value);
                Apply(row);
            }
            return;
        }
        // The topmost tray popup must never be a disabled dialog owner.
        // Dismiss it first and keep the tray usable while reading a document.
        Rectangle area=Screen.FromControl(this).WorkingArea;
        Hide();
        if(details!=null && details.Text!=item.AccessibleName)details.Close();
        if(details==null){
            details=new Details(item,theme,scale,area);
            details.FormClosed+=delegate{details=null;ScheduleRelease();};
            details.Show();
        }
        releaseTimer.Stop();
        if(details.WindowState==FormWindowState.Minimized)details.WindowState=FormWindowState.Normal;
        details.Activate();
    }
    void RefreshState(){
        if(!settings){
            power.Reset(Scheme.Active?1:0);
            return;
        }
        bool active;
        var style=Scheme.GetSettings(out active);
        if(!size.Dragging)size.Reset(style.Diameter);
        if(!trans.Dragging)trans.Reset(style.Transparency);
        if(!hue.Dragging)hue.Reset(style.RGB);
        power.Reset(active?1:0);
        if(!Dragging){
            ClearPreview();
            if(Visible || opening)LoadPreviewSource(active);
        }
    }
    void LoadPreviewSource(bool active){
        try{arrow=Scheme.PreviewSource(active);}catch(Exception){arrow=null;}
    }
    async void Apply(HaloControl row){
        bool displayed=power.Value!=0;
        if(row==power){
            togglePending=!togglePending;
            // Give immediate feedback while Windows reloads the native files.
            // RefreshState reconciles the actual setting on success or rollback.
            power.Reset(displayed?0:1);
        }
        else queued=Selection;
        if(busy)return;
        busy=true;
        try{
            // Keep the UI responsive while Windows reloads all roles. Coalesce
            // repeated slider edits and finish the current commit before exit.
            while(queued!=null || togglePending){
                var edit=queued;
                queued=null;
                if(edit==null)togglePending=false;
                bool previous=displayed;
                await Task.Run(()=>Scheme.Change(previous,edit,App.Recovery));
                displayed=Scheme.Active;
            }
        }catch(Exception error){
            queued=null;
            togglePending=false;
            MessageBox.Show(this,error.Message,"CCursor",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{
            RefreshState();
            busy=false;
            if(closeAfterSave)Close();
            else ScheduleRelease();
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        // A WM_CLOSE forwarded from the tray can be classified by WinForms
        // as TaskManagerClosing even when it came from a middle click.
        if(busy && (e.CloseReason==CloseReason.UserClosing ||
                    e.CloseReason==CloseReason.TaskManagerClosing)){
            closeAfterSave=true;
            e.Cancel=true;
            Hide();
        }
        base.OnFormClosing(e);
    }
    internal void FromTray(Rectangle at,bool options,bool keyboard=false){
        if(settings==options){
            if(Visible){Hide();return;}
            if(unchecked((uint)(Environment.TickCount-dismissed))<200)return;
        }
        Open(at,options);
        if(keyboard)keyboardPointer=Cursor.Position;
    }
    internal static Point Place(Rectangle area,Rectangle icon,Size panel,int gap){
        int right=area.Right-panel.Width-gap,bottom=area.Bottom-panel.Height-gap;
        if(icon.IsEmpty)return new Point(right,bottom);
        // Align the popup with the glyph itself, clear of its top edge.
        int x=icon.Left+(icon.Width-panel.Width)/2;
        int y=icon.Top-panel.Height-gap;
        if(y<area.Top+gap)y=icon.Bottom+gap;
        return new Point(Math.Max(area.Left+gap,Math.Min(x,right)),
                         Math.Max(area.Top+gap,Math.Min(y,bottom)));
    }
    internal void Open(Rectangle? at,bool options=false){
        releaseTimer.Stop();
        opening=true;
        keyboardPointer=null;
        bool firstSettings=options && sliders.Length==0;
        bool switchPanel=settings!=options;
        settings=options;
        try{
            if(firstSettings)CreateSettings();
            var anchor=at??(host==IntPtr.Zero?Rectangle.Empty:Tray.Bounds(host,null));
            var monitor=anchor.IsEmpty?Screen.FromPoint(Cursor.Position):Screen.FromRectangle(anchor);
            Rectangle area=anchor.IsEmpty?monitor.WorkingArea:monitor.Bounds;
            // Move across monitors before measuring DPI, otherwise position only once.
            if(Screen.FromHandle(Handle).DeviceName!=monitor.DeviceName)
                Location=Place(area,anchor,Size,Px(1));
            uint dpi=GetDpiForWindow(Handle);
            if(switchPanel || scale!=dpi/96f)SetScale(dpi);
            if(themeDirty || firstSettings)UpdateTheme();
            if(!busy || firstSettings)RefreshState();
            else if(options && arrow==null)LoadPreviewSource(Scheme.Active);
            Location=Place(area,anchor,Size,Px(1));
            if(!TopMost)TopMost=true;
            Show();
            SetForegroundWindow(Handle);
            Activate();
            (settings?size:power).Focus();
            ArmDismiss(at.HasValue?anchor:Rectangle.Empty);
        }finally{opening=false;}
    }
    protected override void OnDeactivate(EventArgs e){
        base.OnDeactivate(e);
        if(!opening && Visible){
            dismissed=Environment.TickCount;
            Hide();
        }
    }
    protected override void OnVisibleChanged(EventArgs e){
        base.OnVisibleChanged(e);
        if(!Visible){leaveTimer.Stop();ClearPreview();arrow=null;ScheduleRelease();}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Escape){Hide();return true;}
        if(key==Keys.Tab || key==(Keys.Shift|Keys.Tab))keyboardPointer=Cursor.Position;
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x20 && ShowPreview()){m.Result=(IntPtr)1;return;}
        if(host!=IntPtr.Zero && (m.Msg==Tray.Callback || m.Msg==App.OpenMessage)){
            Tray.Received(host,Handle);
            if(m.Msg==Tray.Callback)Tray.Dispatch(host,this,m);
            else Open(null);
            return;
        }
        base.WndProc(ref m);
        if(m.Msg==0x02E0 && scale>0)SetScale(GetDpiForWindow(Handle));
        // Keep notifications while hidden so the next popup picks up a theme change.
        if(m.Msg==0x31A || m.Msg==0x320 || m.Msg==0x31E || m.Msg==0x15 || m.Msg==0x1A){
            themeDirty=true;
            if(Visible && !IsDisposed && !opening && theme!=null)UpdateTheme();
        }
        if(m.Msg==0x001A && Visible && !busy && !opening && !IsDisposed &&
           !Dragging && !power.Capture)RefreshState();
    }
    protected override void OnPaint(PaintEventArgs e){
        if(theme==null)return;
        theme.Paint(e.Graphics,ClientSize,delegate(Graphics g){
            if(settings)using(var pen=new Pen(theme.Rule))g.DrawLine(pen,Px(12),Px(111),Width-Px(12),Px(111));
        });
    }
}
