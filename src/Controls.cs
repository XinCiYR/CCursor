using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed class HaloControl : Control {
    readonly int row,min,max;
    readonly ToolTip tip=new ToolTip{InitialDelay=420,ReshowDelay=160,AutoPopDelay=6000,ShowAlways=true};
    Timer hintTimer;
    int lastHint;
    bool drag,hover;
    // Each slider has its own reset button immediately to the left.
    const int TrackWidth=4,Run=111,PanelWidth=139,Start=9;
    internal MenuAction ResetButton;
    int hue,savedHue;
    static readonly Color[] Spectrum={Color.Red,Color.Yellow,Color.Lime,Color.Cyan,Color.Blue,Color.Magenta,Color.Red};
    static int HueRgb(int degrees){
        int part=degrees%360/60;
        int mix=degrees%60;
        Color a=Spectrum[part],b=Spectrum[part+1];
        int r=(a.R*(60-mix)+b.R*mix+30)/60;
        int g=(a.G*(60-mix)+b.G*mix+30)/60;
        int blue=(a.B*(60-mix)+b.B*mix+30)/60;
        return (r<<16)|(g<<8)|blue;
    }
    Color Tint{get{return Color.FromArgb(unchecked((int)0xff000000)|Value);}}
    internal Appearance Theme {get;private set;}
    internal void SetTheme(Appearance value){
        Theme=value;
        DoubleBuffered=!value.Glass;
    }
    internal event Action Preview;
    protected override void WndProc(ref Message m){
        if(m.Msg==0x20){
            var owner=Parent as HaloWindow;
            if(owner!=null && owner.ShowPreview()){m.Result=(IntPtr)1;return;}
        }
        base.WndProc(ref m);
    }
    int saved;
    internal int Value {get;private set;}
    internal event Action<HaloControl> Commit;
    internal HaloControl(int index){
        row=index;
        min=row==0?32:0;
        max=row==0?120:row==2?1:row==3?360:100;
        SetStyle(ControlStyles.Opaque,true);
        TabIndex=row==2?0:row==3?5:2*row+1;
        TabStop=true;
        AccessibleRole=row==2?AccessibleRole.CheckButton:AccessibleRole.Slider;
        AccessibleName=Lang.Chinese?new[]{"光圈大小","光圈透明度","光圈开关","光圈颜色"}[row]:
            new[]{"Halo size","Halo transparency","Halo switch","Halo color"}[row];
    }
    string Label{
        get{return row==3?"#"+Value.ToString("X6"):row==0?Value+" px":row!=2?Value+"%":Value==1?Lang.Text("已开启","On"):Lang.Text("已关闭","Off");}
    }
    internal bool Dragging {get{return drag;}}
    internal void Reset(int value){
        if(row==3){
            // Keep the red endpoint at the right when the user dragged there.
            // Existing custom RGB colors are preserved until the first edit.
            if(Value!=value)hue=(int)Math.Round(Color.FromArgb(value).GetHue());
            savedHue=hue;
        }
        bool changed=AccessibleDescription==null || saved!=value;
        Value=saved=value;
        if(changed){
            AccessibleDescription=Label;
            string hint=AccessibleName+" · "+AccessibleDescription;
            tip.SetToolTip(this,hint);
            if(ResetButton!=null)tip.SetToolTip(ResetButton,hint);
        }
        Invalidate();
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            if(hintTimer!=null)hintTimer.Dispose();
            tip.Dispose();
        }
        base.Dispose(disposing);
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
    float Fraction {get{return row==3?hue/360f:(float)(Value-min)/(max-min);}}
    void MoveThumb(int x){
        double fraction=Math.Max(0,Math.Min(1,((double)PanelWidth*x/Width-Start)/Run));
        int value=min+(int)Math.Round(fraction*(max-min));
        if(row==3){
            if(hue==value && Value==HueRgb(value))return;
            hue=value;
            Value=HueRgb(hue);
        }else{
            if(Value==value)return;
            Value=value;
        }
        Invalidate();
        Preview();
        // Render every cursor change, but coalesce native tooltip work during
        // bursts of mouse input. A single trailing tick shows the final value.
        if(unchecked((uint)(Environment.TickCount-lastHint))>=16)ShowHint();
        else{
            if(hintTimer==null){
                hintTimer=new Timer{Interval=16};
                hintTimer.Tick+=delegate{ShowHint();};
            }
            hintTimer.Start();
        }
    }
    void ShowHint(){
        if(hintTimer!=null)hintTimer.Stop();
        if(!drag || !Capture || !Visible)return;
        lastHint=Environment.TickCount;
        // Keep the numeric hint out of the halo, even at maximum diameter.
        int axis=(int)Math.Round((Start+Run*Fraction)*Width/PanelWidth);
        int gap=Height/2+70;
        int y=PointToScreen(new Point(axis,-gap-24)).Y<Screen.FromControl(this).Bounds.Top?Height+gap:-gap-24;
        string label=Label;
        using(var font=SystemFonts.MessageBoxFont)
            tip.Show(label,this,axis-TextRenderer.MeasureText(label,font).Width/2,y,1200);
    }
    void EndDrag(){
        drag=false;
        if(hintTimer!=null)hintTimer.Stop();
        tip.Hide(this);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        Focus();
        tip.Hide(this);
        lastHint=unchecked(Environment.TickCount-16);
        drag=true;
        Capture=true;
        if(row!=2){MoveThumb(e.X);Preview();}
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(drag && row!=2)MoveThumb(e.X);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(!drag || e.Button!=MouseButtons.Left)return;
        if(row!=2)MoveThumb(e.X);
        EndDrag();
        Capture=false;
        Invalidate();
        if(row==2?ClientRectangle.Contains(e.Location):Value!=saved)Commit(this);
        if(row!=2)Preview();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(drag && !Capture){EndDrag();Value=saved;hue=savedHue;Invalidate();Preview();}
    }
    protected override bool IsInputKey(Keys keyData){
        return (keyData>=Keys.Left && keyData<=Keys.Down) || base.IsInputKey(keyData);
    }
    protected override void OnKeyDown(KeyEventArgs e){
        base.OnKeyDown(e);
        if(row==2){
            if(e.KeyCode!=Keys.Space && e.KeyCode!=Keys.Enter)return;
        }else{
            int step=e.Shift?5:1;
            int next=row==3?hue:Value;
            switch(e.KeyCode){
                case Keys.Left:case Keys.Down:next=Math.Max(min,next-step);break;
                case Keys.Right:case Keys.Up:next=Math.Min(max,next+step);break;
                case Keys.Home:next=min;break;
                case Keys.End:next=max;break;
                default:return;
            }
            if(row==3){hue=next;Value=HueRgb(next);Invalidate();}
            else Value=next;
        }
        e.SuppressKeyPress=true;
        if(row==2 || Value!=saved)Commit(this);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    static void Stroke(Graphics g,Color color,float width,float x1,float y1,float x2,float y2){
        using(var pen=new Pen(color,width)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            g.DrawLine(pen,x1,y1,x2,y2);
        }
    }
    static void Dot(Graphics g,Color color,float x,float y,float radius){
        using(var brush=new SolidBrush(color))g.FillEllipse(brush,x-radius,y-radius,radius*2,radius*2);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(Theme!=null)Theme.Paint(e.Graphics,ClientSize,Draw);
    }
    internal void Draw(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ScaleTransform(Width/(row==2?58f:PanelWidth),Height/(row==2?36f:38f));
        Color accent=Theme.Accent;
        if(row!=2){
            float x=Start+Run*Fraction;
            if(row==3){
                using(var gradient=new LinearGradientBrush(new Point(Start,19),new Point(Start+Run,19),Color.Red,Color.Red)){
                    gradient.InterpolationColors=new ColorBlend{
                        Colors=Spectrum,Positions=new[]{0f,1/6f,2/6f,0.5f,4/6f,5/6f,1f}};
                    using(var pen=new Pen(gradient,TrackWidth)){
                        pen.StartCap=pen.EndCap=LineCap.Round;
                        g.DrawLine(pen,Start,19,Start+Run,19);
                    }
                }
                accent=Tint;
            }else{
                Stroke(g,Theme.Track,TrackWidth,Start,19,Start+Run,19);
                if(Value>min)Stroke(g,accent,TrackWidth,Start,19,x,19);
            }
            Dot(g,Color.FromArgb(38,0,0,0),x,19.6f,8.9f);
            Dot(g,row!=3 && Theme.Dark?Color.FromArgb(69,69,69):Color.White,x,19,8.5f);
            Dot(g,accent,x,19,drag?4:hover?6:5);
        }else{
            bool on=Value!=0;
            if(on)Stroke(g,accent,20,19,18,39,18);
            else{
                using(var outline=new GraphicsPath())
                using(var pen=new Pen(Theme.Track,1.25f)){
                    outline.AddArc(9.5f,8.5f,19,19,90,180);
                    outline.AddArc(29.5f,8.5f,19,19,270,180);
                    outline.CloseFigure();
                    g.DrawPath(pen,outline);
                }
            }
            Dot(g,on?Theme.Knob:Theme.Ink,on?39:19,18,hover?6.8f:6.1f);
        }
        if(Focused && ShowFocusCues){
            using(var pen=new Pen(Theme.Ink,1)){
                pen.DashStyle=DashStyle.Dot;
                g.DrawRectangle(pen,4,4,row==2?50:PanelWidth-8,row==2?28:30);
            }
        }
    }
}
