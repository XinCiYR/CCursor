using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Icon-only buttons with individual hover hints and keyboard focus.
internal sealed class MenuAction : Control {
    static readonly string[] Names=Lang.Chinese?new[]{"恢复默认光圈大小","恢复默认光圈透明度","恢复默认光圈颜色",
        "关于 CCursor","隐私说明","MIT 许可证","退出 CCursor"}:
        new[]{"Reset halo size","Reset halo transparency","Reset halo color",
            "About CCursor","Privacy","MIT License","Quit CCursor"};
    internal const int ResetSize=0,ResetOpacity=1,Yellow=2,About=3,Privacy=4,License=5,Quit=6;
    internal bool IsReset {get{return Index<About;}}
    internal readonly int Index;
    internal Appearance Theme;
    bool hover;
    internal MenuAction(int index,ToolTip tip){
        Index=index;
        TabIndex=IsReset?2*index:3+index;
        TabStop=true;
        AccessibleRole=AccessibleRole.PushButton;
        AccessibleName=Names[index];
        Cursor=System.Windows.Forms.Cursors.Hand;
        SetStyle(ControlStyles.Opaque|ControlStyles.Selectable|ControlStyles.StandardClick,true);
        if(IsReset)return; // The slider supplies the current value in its hint.
        string label=AccessibleName;
        if(index==About)label+="  ·  "+ProductVersion;
        if(index==Quit)label+=Lang.Text("（保留当前光圈设置）"," (keep current settings)");
        tip.SetToolTip(this,label);
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnKeyDown(KeyEventArgs e){
        base.OnKeyDown(e);
        if(e.KeyCode==Keys.Space || e.KeyCode==Keys.Enter){
            e.SuppressKeyPress=true;
            OnClick(EventArgs.Empty);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Theme!=null)Theme.Paint(e.Graphics,ClientSize,Draw);
    }
    void Draw(Graphics g){
        float scale=Width/(IsReset?35f:40f);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(IsReset?scale*19:Width/2f,Height/2f);
        g.ScaleTransform(scale,scale);
        using(var pen=new Pen(Theme.Ink,1.45f)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            pen.LineJoin=LineJoin.Round;
            if(hover)using(var bg=new SolidBrush(Color.FromArgb(24,Theme.Ink)))g.FillEllipse(bg,-14,-14,28,28);
            if(Index==ResetSize){
                g.DrawArc(pen,-7,-7,14,14,82,283);
                g.DrawPolygon(pen,new[]{new PointF(-0.7f,-1.4f),new PointF(7.3f,2.9f),
                    new PointF(3.7f,3.8f),new PointF(2.6f,7.6f)});
            }else if(Index==ResetOpacity){
                using(var half=new SolidBrush(Theme.Ink))g.FillPie(half,-6.6f,-6.6f,13.2f,13.2f,90,180);
                g.DrawEllipse(pen,-6.6f,-6.6f,13.2f,13.2f);
            }else if(Index==Yellow){
                var gold=Color.FromArgb(unchecked((int)0xff000000)|Cursors.Style.Yellow);
                using(var brush=new SolidBrush(Color.FromArgb(hover?182:120,gold)))
                    g.FillEllipse(brush,-7.5f,-7.5f,15,15);
                using(var edge=new Pen(Theme.Dark?Color.FromArgb(205,gold):Color.FromArgb(192,174,134,0),1.1f))
                    g.DrawEllipse(edge,-7.5f,-7.5f,15,15);
            }else{
                switch(Index){
                    case About:
                        g.DrawEllipse(pen,-7.5f,-7.5f,15,15);
                        g.DrawLine(pen,0,0,0,4);
                        g.DrawLine(pen,0,-3.6f,0,-3.3f);
                        break;
                    case Privacy:
                        using(var shield=new GraphicsPath()){
                            shield.AddLines(new[]{new PointF(-6.4f,-5.6f),new PointF(0,-8),new PointF(6.4f,-5.6f)});
                            shield.AddBezier(6.4f,-5.6f,7,2,5,5,0,8);
                            shield.AddBezier(0,8,-5,5,-7,2,-6.4f,-5.6f);
                            g.DrawPath(pen,shield);
                        }
                        g.DrawLines(pen,new[]{new PointF(-3,0),new PointF(-0.7f,2.3f),new PointF(3,-2)});
                        break;
                    case License:
                        g.DrawPolygon(pen,new[]{new PointF(-6,-8),new PointF(2,-8),new PointF(6,-4),new PointF(6,8),new PointF(-6,8)});
                        g.DrawLines(pen,new[]{new PointF(1.5f,-8),new PointF(1.5f,-3.5f),new PointF(6,-3.5f)});
                        g.DrawLine(pen,-3,0,3,0);g.DrawLine(pen,-3,3.5f,1,3.5f);
                        break;
                    case Quit:
                        g.DrawLines(pen,new[]{new PointF(0,-7),new PointF(-7,-7),new PointF(-7,7),new PointF(0,7)});
                        g.DrawLine(pen,-1,0,8,0);
                        g.DrawLines(pen,new[]{new PointF(4,-4),new PointF(8,0),new PointF(4,4)});
                        break;
                }
            }
            if(Focused && ShowFocusCues){
                pen.Color=Theme.Accent;pen.DashStyle=DashStyle.Dot;
                float r=14;
                g.DrawRectangle(pen,-r,-r,2*r,2*r);
            }
        }
    }
}

// Let RichEdit handle text selection, copying and navigation. Draw only the
// scroll thumb in the margin, so the track always matches the page surface.
internal sealed class DocumentView : Panel {
    const int GetScrollPos=0x4dd,SetScrollPos=0x4de;
    [DllImport("user32")] static extern IntPtr SendMessageW(IntPtr h,int msg,IntPtr w,ref Point p);
    readonly RichTextBox text;
    readonly Color ink;
    int contentHeight,grab=-1;
    bool hover;
    internal DocumentView(string content,Font font,Appearance theme,float scale){
        DoubleBuffered=true;
        BackColor=theme.Surface;
        ink=theme.Ink;
        Padding=new Padding(0,0,(int)Math.Round(15*scale),0);
        text=new RichTextBox{ReadOnly=true,WordWrap=true,DetectUrls=false,
            ScrollBars=RichTextBoxScrollBars.None,Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,
            Font=font,BackColor=theme.Surface,ForeColor=ink};
        text.ContentsResized+=delegate(object sender,ContentsResizedEventArgs e){
            contentHeight=e.NewRectangle.Height;
            Invalidate();
        };
        text.VScroll+=delegate{Invalidate();};
        text.Resize+=delegate{Invalidate();};
        text.MouseWheel+=delegate(object sender,MouseEventArgs e){OnMouseWheel(e);};
        text.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Modifiers!=Keys.None || Range==0)return;
            int page=Math.Max(text.Font.Height,Height-text.Font.Height);
            switch(e.KeyCode){
                case Keys.PageDown:Offset+=page;break;
                case Keys.PageUp:Offset-=page;break;
                case Keys.Home:Offset=0;break;
                case Keys.End:Offset=Range;break;
                default:return;
            }
            e.SuppressKeyPress=true;
        };
        text.Text=content;
        Controls.Add(text);
    }
    int Range {get{return Math.Max(0,contentHeight-text.ClientSize.Height);}}
    int Offset {
        get{
            Point p=Point.Empty;
            SendMessageW(text.Handle,GetScrollPos,IntPtr.Zero,ref p);
            return p.Y;
        }
        set{
            var p=new Point(0,Math.Max(0,Math.Min(Range,value)));
            SendMessageW(text.Handle,SetScrollPos,IntPtr.Zero,ref p);
            Invalidate();
        }
    }
    int ThumbHeight {get{return Math.Min(Height,Math.Max(2*Padding.Right,Height*Height/Math.Max(1,contentHeight)));}}
    int ThumbTop {get{return (int)Math.Round((Height-ThumbHeight)*Math.Min(1,Offset/(double)Math.Max(1,Range)));}}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(Range==0 || Height<=Padding.Right)return;
        int top=ThumbTop;
        float x=Width-Padding.Right/2f,w=Padding.Right*(hover || grab>=0?0.34f:0.21f);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var pen=new Pen(SystemInformation.HighContrast?ink:Color.FromArgb(hover?180:118,ink),w)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            g.DrawLine(pen,x,top+w/2,x,top+ThumbHeight-w/2);
        }
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left || Range==0)return;
        text.Focus();
        int dy=e.Y-ThumbTop;
        if(dy<0 || dy>=ThumbHeight)Offset+=dy<0?-Height:Height;
        else{grab=dy;Capture=true;}
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(grab>=0)Offset=(int)Math.Round((e.Y-grab)*(double)Range/Math.Max(1,Height-ThumbHeight));
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(!Capture){grab=-1;Invalidate();}
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        int lines=SystemInformation.MouseWheelScrollLines;
        int distance=lines<0?Height:lines*text.Font.Height;
        Offset-=(int)Math.Round(e.Delta/120.0*distance);
        var handled=e as HandledMouseEventArgs;
        if(handled!=null)handled.Handled=true;
    }
}

internal sealed class Details : Form {
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int data,int length);
    internal static string Content(int page){
        if(page==MenuAction.License){
            using(var input=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("CCursor.License")))
                // Reflow hard line breaks without changing the license wording.
                return input.ReadToEnd().TrimEnd().Replace("\r\n","\n")
                    .Replace("\n\n","\r").Replace('\n',' ').Replace("\r","\r\n\r\n");
        }
        if(!Lang.Chinese){
            if(page==MenuAction.Privacy)return
                "CCursor runs offline. It never uploads data, tracks mouse movement or captures your screen."+
                "\r\n\r\nIt reads your cursors and Windows theme. Switching the halo changes cursor settings for your account."+
                "\r\n\r\nCursor images, preferences and backups are stored in\r\n%LOCALAPPDATA%\\CCursor.\r\nTurn off the halo and check that your cursors are restored before uninstalling.";
            return "CCursor   v"+typeof(App).Assembly.GetName().Version.ToString(3)+
                "\r\n\r\nLeft-click the tray icon for the switch. Right-click for settings. Click the icon next to a slider to reset it."+
                "\r\n\r\nTurning off the halo restores your cursors. Quitting CCursor keeps your current settings."+
                "\r\n\r\n© 2026 CCursor contributors  ·  MIT";
        }
        if(page==MenuAction.Privacy)return
            "CCursor 仅在本机运行，不联网、不上传数据，不记录鼠标轨迹或截取屏幕。"+
            "\r\n\r\n程序读取指针图像和 Windows 主题，切换光圈时会修改当前用户的系统指针设置。"+
            "\r\n\r\n指针图像、偏好和原设置备份保存在本机的\r\n%LOCALAPPDATA%\\CCursor 目录。"+
            "\r\n请在卸载前关闭光圈，确认原指针已恢复。";
        return "CCursor   v"+typeof(App).Assembly.GetName().Version.ToString(3)+
            "\r\n\r\n左键打开光圈开关，右键调整外观。\r\n点击滑条左侧图标，单独恢复该项默认值。"+
            "\r\n\r\n关闭光圈可恢复原指针。退出应用会保留当前设置。"+
            "\r\n\r\n© 2026 CCursor contributors  ·  MIT";
    }
    readonly Font bodyFont;
    internal Details(MenuAction item,Appearance theme,float scale,Rectangle area){
        bool license=item.Index==MenuAction.License;
        Text=item.AccessibleName;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;
        StartPosition=FormStartPosition.Manual;
        BackColor=theme.Surface;
        ClientSize=new Size(Math.Min(area.Width-40,(int)((license?590:Lang.Chinese?380:430)*scale)),
            Math.Min(area.Height-80,(int)((license?488:Lang.Chinese?265:290)*scale)));
        Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
        Padding=new Padding((int)(20*scale),(int)(20*scale),(int)(5*scale),(int)(20*scale));
        bodyFont=new Font(license || !Lang.Chinese?"Segoe UI":"Microsoft YaHei UI",14*scale,
            FontStyle.Regular,GraphicsUnit.Pixel);
        Controls.Add(new DocumentView(Content(item.Index),bodyFont,theme,scale){Dock=DockStyle.Fill});
        int mode=theme.Dark?1:0;
        DwmSetWindowAttribute(Handle,20,ref mode,4);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Escape){Close();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    protected override void Dispose(bool disposing){
        base.Dispose(disposing);
        if(disposing && bodyFont!=null)bodyFont.Dispose();
    }
}
