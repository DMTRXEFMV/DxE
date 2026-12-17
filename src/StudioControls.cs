using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Render all surfaces from logical bounds at the monitor's DPI. A window Region
// would clip rounded corners to a binary mask and lose the antialiased edge.
internal sealed partial class StudioWindow {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    internal static void EnableDpi(){
        try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}
        catch(EntryPointNotFoundException){}
        SetProcessDPIAware();
    }
    float zoom=1;
    int Px(float units){return (int)Math.Round(units*zoom,MidpointRounding.AwayFromZero);}
    Rectangle R(int x,int y,int w,int h){return Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));}
    static float ScaleFor(int dpi,Size available){
        float ideal=Math.Max(96,dpi)/96f;
        float fit=Math.Min((available.Width-24*ideal)/956f,(available.Height-49*ideal)/613f);
        return Math.Max(.65f,Math.Min(1.12f*ideal,fit));
    }
    void SizeEditor(int dpi,Rectangle workArea){
        zoom=ScaleFor(dpi,workArea.Size);
        ClientSize=R(0,0,956,613).Size;
    }
    void InitialSize(){
        int dpi=96;
        try{dpi=(int)GetDpiForSystem();}catch(EntryPointNotFoundException){using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=(int)g.DpiX;}
        SizeEditor(dpi,Screen.FromPoint(Cursor.Position).WorkingArea);
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        int dpi=96;
        try{dpi=(int)GetDpiForWindow(Handle);}catch(EntryPointNotFoundException){return;}
        var work=Screen.FromHandle(Handle).WorkingArea;
        if(Math.Abs(ScaleFor(dpi,work.Size)-zoom)>.001f){
            SizeEditor(dpi,work);
            Location=new Point(work.X+(work.Width-Width)/2,work.Y+(work.Height-Height)/2);
            Draw();
        }
    }
    [StructLayout(LayoutKind.Sequential)]struct SuggestedRect{public int Left,Top,Right,Bottom;}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x02E0&&m.LParam!=IntPtr.Zero&&page!=null&&!Disposing){
            var box=(SuggestedRect)Marshal.PtrToStructure(m.LParam,typeof(SuggestedRect));
            var area=Screen.FromRectangle(Rectangle.FromLTRB(box.Left,box.Top,box.Right,box.Bottom)).WorkingArea;
            SizeEditor((int)(m.WParam.ToInt64()&65535),area);
            Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,box.Left)),Math.Max(area.Top,Math.Min(area.Bottom-Height,box.Top)));
            Draw();m.Result=IntPtr.Zero;return;
        }
        base.WndProc(ref m);
    }
    static void Quality(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.CompositingQuality=CompositingQuality.HighQuality;
    }
    static GraphicsPath Outline(RectangleF r,float radius){
        var path=new GraphicsPath();
        float s=Math.Min(2*radius,Math.Min(r.Width,r.Height));
        if(s<1){path.AddRectangle(r);return path;}
        path.AddArc(r.Left,r.Top,s,s,180,90);path.AddArc(r.Right-s,r.Top,s,s,270,90);
        path.AddArc(r.Right-s,r.Bottom-s,s,s,0,90);path.AddArc(r.Left,r.Bottom-s,s,s,90,90);
        path.CloseFigure();return path;
    }
    static void Round(Graphics g,RectangleF b,float radius,Color fill,Color stroke,float width){
        float inset=Math.Max(.5f,width*.5f);
        b.Inflate(-inset,-inset);
        if(b.Width<1||b.Height<1)return;
        using(var path=Outline(b,radius)){
            if(fill.A!=0)using(var brush=new SolidBrush(fill))g.FillPath(brush,path);
            if(width>0&&stroke.A!=0)using(var pen=new Pen(stroke,width))g.DrawPath(pen,path);
        }
    }
    static Color Mix(Color a,Color b,float t){
        return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    }
    static void TypeLine(Graphics g,string value,Font font,Color color,RectangleF box,bool center=false,bool wrap=false){
        if(String.IsNullOrEmpty(value)||box.Width<2||box.Height<2)return;
        using(var brush=new SolidBrush(color))
        using(var format=new StringFormat(StringFormat.GenericTypographic)){
            format.Alignment=center?StringAlignment.Center:StringAlignment.Near;
            format.LineAlignment=StringAlignment.Center;format.Trimming=StringTrimming.EllipsisCharacter;
            format.FormatFlags=wrap?StringFormatFlags.LineLimit:StringFormatFlags.NoWrap;
            g.DrawString(value,font,brush,box,format);
        }
    }
    static void ArtImage(Graphics g,Image image,Rectangle rect){
        var state=g.Save();
        g.PixelOffsetMode=PixelOffsetMode.Half;
        using(var attr=new System.Drawing.Imaging.ImageAttributes()){
            attr.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(image,rect,0,0,image.Width,image.Height,GraphicsUnit.Pixel,attr);
        }
        g.Restore(state);
    }
    // Line icons share a 24-unit grid, kept vector all the way to the display.
    static void Symbol(Graphics g,int id,Color color,RectangleF box){
        var save=g.Save();g.TranslateTransform(box.X,box.Y);g.ScaleTransform(box.Width/24,box.Height/24);
        using(var p=new Pen(color,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            switch(id){
            case 0:
                for(int i=0;i<4;i++)using(var rect=Outline(new RectangleF(3+i%2*11,3+i/2*11,7,7),1.2f))g.DrawPath(p,rect);break;
            case 1:
                using(var path=new GraphicsPath()){
                    path.AddBezier(7,5,4,5,3,7,2,15);path.AddBezier(2,15,1,22,6,20,8,16);
                    path.AddLine(8,16,16,16);path.AddBezier(16,16,18,20,23,22,22,15);
                    path.AddBezier(22,15,21,7,20,5,17,5);path.CloseFigure();g.DrawPath(p,path);
                }
                g.DrawLine(p,6,11,10,11);g.DrawLine(p,8,9,8,13);g.DrawLine(p,15,12,15.4f,12);g.DrawLine(p,18,10,18.4f,10);break;
            case 2:
                using(var rect=Outline(new RectangleF(3,4,18,16),2))g.DrawPath(p,rect);
                g.DrawEllipse(p,7,8,2,2);g.DrawLines(p,new[]{new Point(4,17),new Point(9,13),new Point(12,16),new Point(17,10),new Point(21,14)});break;
            case 3:
                g.DrawLines(p,new[]{new Point(7,7),new Point(2,12),new Point(7,17)});
                g.DrawLines(p,new[]{new Point(17,7),new Point(22,12),new Point(17,17)});g.DrawLine(p,14,4,10,20);break;
            case 4:
                g.DrawArc(p,4,4,16,16,-30,285);g.DrawLine(p,19,3,19,8);g.DrawLine(p,14,8,19,8);break;
            case 5:
                g.DrawLine(p,3,7,8,7);g.DrawEllipse(p,8,4,6,6);g.DrawLine(p,14,7,21,7);
                g.DrawLine(p,3,17,12,17);g.DrawEllipse(p,12,14,6,6);g.DrawLine(p,18,17,21,17);break;
            case 12:
                g.DrawLines(p,new[]{new Point(3,7),new Point(20,7),new Point(16,3)});
                g.DrawLines(p,new[]{new Point(21,17),new Point(4,17),new Point(8,21)});break;
            case 11:
                using(var rect=Outline(new RectangleF(2,6,17,12),2))g.DrawPath(p,rect);
                g.DrawLine(p,22,10,22,14);g.DrawLine(p,6,10,6,14);g.DrawLine(p,10,10,10,14);break;
            case 10:
                using(var bezel=Outline(new RectangleF(2,5,20,14),3))g.DrawPath(p,bezel);
                g.DrawLine(p,18,11,18,13);break;
            case 6:g.DrawLines(p,new[]{new Point(6,10),new Point(12,16),new Point(18,10)});break;
            case 7:p.Width=2.5f;g.DrawLines(p,new[]{new Point(5,12),new Point(10,17),new Point(19,7)});break;
            case 8:g.DrawEllipse(p,7,7,10,10);for(int i=0;i<8;i++){double a=i*Math.PI/4;float x=(float)Math.Sin(a),y=(float)Math.Cos(a);g.DrawLine(p,12+8*x,12+8*y,12+10*x,12+10*y);}break;
            case 9:
                using(var moon=new GraphicsPath()){
                    moon.AddBezier(10,3,-2,7,4,25,16,20);moon.AddBezier(16,20,18,19,20,17,21,15);
                    moon.AddBezier(21,15,13,18,7,10,10,3);g.DrawPath(p,moon);
                }break;
            }
        }
        g.Restore(save);
    }
    sealed class Caption:Label {
        public bool Dot;
        public Caption(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;Quality(g);
            float h=Font.Size;
            var bounds=new RectangleF(0,0,Width,Height);
            if(Image!=null){
                int s=(int)Math.Min(Height*.72f,h*1.35f);
                ArtImage(g,Image,new Rectangle(0,(Height-s)/2,s,s));bounds.X=s+h*.5f;bounds.Width-=bounds.X;
            }else if(Dot){
                float s=h*.55f;
                using(var b=new SolidBrush(ForeColor))g.FillEllipse(b,1,(Height-s)*.5f,s,s);
                bounds.X=h*1.2f;bounds.Width-=bounds.X;
            }
            TypeLine(g,Text,Font,ForeColor,bounds,false,Height>=h*2.6f);
        }
    }
    sealed class SurfacePanel:Panel {
        public SurfacePanel(){DoubleBuffered=true;}
    }
    sealed class KeyButton:Button {
        public float Unit;
        public bool On,IsSwitch,Swatch;
        public int Glyph=-1;
        public Color Line,Highlight;
        public Action<Graphics> Content;
        bool over,down;
        public KeyButton(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.AllPaintingInWmPaint,true);
        }
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=down=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){down=e.Button==MouseButtons.Left;Invalidate();base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
        protected override void OnLostFocus(EventArgs e){down=false;Invalidate();base.OnLostFocus(e);}
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space){down=true;Invalidate();}base.OnKeyDown(e);}
        protected override void OnKeyUp(KeyEventArgs e){down=false;Invalidate();base.OnKeyUp(e);}
        protected override void OnPaintBackground(PaintEventArgs e){}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;var bg=Parent==null?BackColor:Parent.BackColor;
            g.Clear(IsSwitch?BackColor:bg);Quality(g);
            float u=Unit;bool focus=Focused&&ShowFocusCues;
            var rect=new RectangleF(0,0,Width,Height);
            Color fill=BackColor;
            bool nav=Glyph>=0&&Glyph<=5||Glyph==10||Glyph==11||Glyph==12;
            if(IsSwitch){
                float h=22*u,w=40*u;
                var r=new RectangleF((Width-w)/2,(Height-h)/2,w,h);
                Color track=On?Highlight:Mix(bg,ForeColor,.35f);
                Round(g,r,h*.5f,over?Mix(track,ForeColor,.15f):track,Color.Transparent,0);
                float size=h-7*u;using(var dot=new SolidBrush(On?C("#10151d"):Color.White))
                    g.FillEllipse(dot,On?r.Right-size-3.5f*u:r.Left+3.5f*u,r.Y+3.5f*u,size,size);
                if(focus){r.Inflate(3*u,3*u);Round(g,r,h,Color.Transparent,ForeColor,1.5f*u);}
                return;
            }
            if(over||down)fill=Mix(fill,ForeColor,down?.17f:.085f);
            float edge=FlatAppearance.BorderSize>0?1.8f*u:Math.Max(1,u*.85f);
            Color border=FlatAppearance.BorderSize>0?FlatAppearance.BorderColor:nav?Color.Transparent:On?fill:Line;
            if(focus){border=On?ForeColor:Highlight;edge=2*u;}
            float radius=Height>60*u?13*u:9*u;
            if(border==fill||Swatch&&!focus)border=Color.Transparent;
            Round(g,rect,radius,fill,border,edge);
            if(nav&&On){
                Round(g,new RectangleF(1*u,10*u,4*u,Height-20*u),2*u,ForeColor,Color.Transparent,0);
            }
            if(Content!=null){Content(g);return;}
            if(Swatch){
                if(On)Symbol(g,7,ForeColor,new RectangleF(Width/2f-11*u,Height/2f-11*u,22*u,22*u));
                return;
            }
            if(Glyph>=0){
                float offset=nav?14*u:13*u;
                Symbol(g,Glyph,ForeColor,new RectangleF(offset,Height/2f-8.5f*u,17*u,17*u));
                rect.X=offset+26*u;rect.Width-=rect.X+4*u;
            }else rect.Inflate(-5*u,-2*u);
            if(Image!=null){
                bool thumb=TextImageRelation==TextImageRelation.ImageAboveText&&Image.Width>Image.Height*1.4;
                int w=thumb?Math.Min(Width-(int)(14*u),(int)(150*u)):(int)Math.Round(34*u),h=thumb?(int)Math.Round(w*.45):w;
                int y=(int)Math.Round((Height-h-27*u)/2f);
                ArtImage(g,Image,new Rectangle((Width-w)/2,y,w,h));
                rect.Y=y+h+4*u;rect.Height=23*u;
            }
            TypeLine(g,Text,Font,ForeColor,rect,Glyph<0,Text.IndexOf('\n')>=0);
        }
    }
    sealed class ListField:ComboBox {
        public Color Edge,Hover,Fill;
        public float Unit;
        public ListField(){
            DropDownStyle=ComboBoxStyle.DropDownList;DrawMode=DrawMode.OwnerDrawFixed;
            FlatStyle=FlatStyle.Flat;IntegralHeight=false;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.AllPaintingInWmPaint,true);
        }
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
        protected override void OnPaintBackground(PaintEventArgs e){}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;var bg=Parent==null?Fill:Parent.BackColor;
            g.Clear(bg);Quality(g);float u=Unit;
            Round(g,ClientRectangle,8*u,Fill,Focused?Hover:Edge,Focused?1.5f*u:Math.Max(1,u*.9f));
            var area=new RectangleF(11*u,0,Width-38*u,Height);
            if(SelectedIndex>=0)TypeLine(g,GetItemText(Items[SelectedIndex]),Font,ForeColor,area);
            Symbol(g,6,ForeColor,new RectangleF(Width-25*u,(Height-17*u)/2f,17*u,17*u));
        }
        protected override void OnDrawItem(DrawItemEventArgs e){
            if(e.Index<0||e.Index>=Items.Count)return;
            var g=e.Graphics;Quality(g);
            bool highlight=(e.State&DrawItemState.Selected)!=0;
            using(var b=new SolidBrush(highlight?Hover:Fill))g.FillRectangle(b,e.Bounds);
            var r=e.Bounds;r.Inflate(-(int)(9*Unit),0);
            TypeLine(g,GetItemText(Items[e.Index]),Font,highlight?C("#10151d"):ForeColor,r);
        }
    }
    readonly ToolTip tips=new ToolTip{ShowAlways=true,AutoPopDelay=10000};
    Color edge;
    Font FontAt(float size,int face=-1){
        string family=Looks.Fonts[face<0?d.Face:face];
        float pixels=(float)Math.Round(zoom*Math.Max(11.9f,size*1.35f),1);
        string key=family+"-"+pixels;
        if(!fonts.ContainsKey(key))fonts[key]=Looks.GetFont(family,pixels,GraphicsUnit.Pixel);
        return fonts[key];
    }
    Caption L(Control parent,string text,int x,int y,int w,int h,float size=10,bool sub=false){
        var l=new Caption{Text=text,AutoSize=false,Bounds=R(x,y,w,h),ForeColor=sub?muted:ink,Font=FontAt(size),UseMnemonic=false};
        l.TextChanged+=(s,e)=>tips.SetToolTip(l,l.Text);
        if(!String.IsNullOrEmpty(text))tips.SetToolTip(l,text);
        parent.Controls.Add(l);return l;
    }
    KeyButton B(Control p,string text,int x,int y,int w,int h,Action click,bool on=false){
        var b=new KeyButton{Text=text,Bounds=R(x,y,w,h),Unit=zoom,On=on,Line=Mix(surface,ink,.07f),Highlight=d.Light?ink:accent,
            ForeColor=on?C("#10141a"):ink,BackColor=on?accent:surface,Font=FontAt(10),UseMnemonic=false,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;
        b.Click+=(s,e)=>click();p.Controls.Add(b);return b;
    }
    // The edit control retains native caret, selection, IME and keyboard behavior.
    // In display mode use the same font renderer as the rest of the window.
    sealed class Entry:TextBox {
        public Entry(){SetStyle(ControlStyles.UserPaint,true);}
        protected override void OnGotFocus(EventArgs e){
            SetStyle(ControlStyles.UserPaint,false);base.OnGotFocus(e);Invalidate();
        }
        protected override void OnLostFocus(EventArgs e){
            base.OnLostFocus(e);SetStyle(ControlStyles.UserPaint,true);Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(BackColor);Quality(g);
            using(var brush=new SolidBrush(ForeColor))
            using(var format=new StringFormat(StringFormat.GenericTypographic)){
                format.LineAlignment=StringAlignment.Center;
                format.Trimming=MaxLength>256?StringTrimming.EllipsisPath:StringTrimming.EllipsisCharacter;
                format.FormatFlags=StringFormatFlags.NoWrap;
                g.DrawString(Text,Font,brush,ClientRectangle,format);
            }
        }
    }
    TextBox Input(string val,int x,int y,int width,int max,Action<string> changed){
        var host=new SurfacePanel{Bounds=R(x,y,width,34),BackColor=back};
        var t=new Entry{Text=val,Font=FontAt(10),BorderStyle=BorderStyle.None,ForeColor=ink,BackColor=surface,MaxLength=max,Width=host.Width-Px(22)};
        t.Location=new Point(Px(11),Math.Max(1,(host.Height-t.PreferredHeight)/2));
        tips.SetToolTip(t,t.Text);
        t.TextChanged+=(s,e)=>{tips.SetToolTip(t,t.Text);changed(t.Text);};
        t.GotFocus+=(s,e)=>host.Invalidate();t.LostFocus+=(s,e)=>host.Invalidate();
        host.Paint+=(s,e)=>{
            var g=e.Graphics;Quality(g);
            Round(g,host.ClientRectangle,8*zoom,surface,t.Focused?(d.Light?ink:accent):edge,t.Focused?1.5f*zoom:Math.Max(1,.9f*zoom));
        };
        host.Click+=(s,e)=>t.Focus();host.Controls.Add(t);page.Controls.Add(host);return t;
    }
    ComboBox Select(string[] items,int selected,int x,int y,int w,Action<int> change){
        var c=new ListField{Font=FontAt(10),Unit=zoom,BackColor=surface,Fill=surface,Edge=edge,Hover=accent,ForeColor=ink,
            ItemHeight=Px(34)-6,Location=new Point(Px(x),Px(y)),Width=Px(w),DropDownHeight=Px(280)};
        c.Items.AddRange(items);if(selected>=0&&selected<items.Length)c.SelectedIndex=selected;
        tips.SetToolTip(c,c.Text);c.SelectedIndexChanged+=(s,e)=>tips.SetToolTip(c,c.Text);
        c.SelectionChangeCommitted+=(s,e)=>{if(c.SelectedIndex>=0)change(c.SelectedIndex);};page.Controls.Add(c);return c;
    }
    void Toggle(string name,int y,bool enabled,Action<bool> set){
        var row=new SurfacePanel{Bounds=R(5,y-3,699,42),BackColor=back};
        page.Controls.Add(row);
        Color fill=Mix(back,surface,.65f);
        row.Paint+=(s,e)=>{Quality(e.Graphics);Round(e.Graphics,row.ClientRectangle,9*zoom,fill,Color.Transparent,0);};
        var label=L(row,name,13,3,601,36,10);label.BackColor=fill;
        var b=B(row,enabled?"Вкл":"Выкл",636,4,58,34,()=>{set(!enabled);Draw();},enabled);
        b.IsSwitch=true;b.Highlight=accent;b.ForeColor=ink;b.BackColor=fill;
        b.AccessibleName=name+(enabled?" · включено":" · выключено");b.AccessibleRole=AccessibleRole.CheckButton;
        label.Cursor=Cursors.Hand;label.Click+=(s,e)=>b.PerformClick();
    }
}
