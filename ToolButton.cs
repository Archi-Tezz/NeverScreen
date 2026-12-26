using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NeverScreen {
// Иконки рисуются шрифтом Windows в текущем DPI. Таймер работает только во время перехода.
internal sealed class ToolButton : Button {
    readonly Timer timer=new Timer{Interval=16};
    readonly Font glyphFont=new Font("Segoe MDL2 Assets",11,FontStyle.Regular,GraphicsUnit.Point);
    readonly string glyph;
    readonly bool primary;
    bool hover,down,active;
    float glow;
    public bool Active {set{active=value;Invalidate();}}
    public ToolButton(string glyph,string label,bool primary) {
        this.glyph=glyph;this.primary=primary;AccessibleName=label; Cursor=Cursors.Hand;
        Size=new Size(27,27);Margin=new Padding(1,0,1,0);
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;DoubleBuffered=true;
        timer.Tick+=delegate{
            float target=hover?1:0;glow+=(target-glow)*.30f;
            if(Math.Abs(target-glow)<.025f){glow=target;timer.Stop();}Invalidate();
        };
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;timer.Start();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;down=false;timer.Start();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        Color bg=primary?Color.FromArgb(223,193,148):active?Color.FromArgb(76,50,73):Parent.BackColor;
        int lift=(int)(glow*20);
        bg=Color.FromArgb(Math.Min(255,bg.R+lift),Math.Min(255,bg.G+lift),Math.Min(255,bg.B+lift));
        var r=Rectangle.Inflate(ClientRectangle,down?-3:-1,down?-3:-1);
        using(var path=new GraphicsPath())using(var fill=new SolidBrush(bg)){
            int d=12;path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();
            g.FillPath(fill,path);
        }
        var fg=primary?Color.FromArgb(42,26,34):active?Color.FromArgb(252,224,205):Color.FromArgb(218,228,239);
        if(AccessibleName=="Стрелка" || AccessibleName=="Выбор" || AccessibleName=="Пикселизация"){
            var state=g.Save();g.TranslateTransform(r.X+r.Width/2f,r.Y+r.Height/2f);float scale=r.Height/34f;g.ScaleTransform(scale,scale);
            using(var pen=new Pen(fg,1.8f))using(var brush=new SolidBrush(fg)){
                pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
                if(AccessibleName=="Стрелка"){g.DrawLine(pen,-8,8,7,-7);g.DrawLines(pen,new[]{new Point(-2,-7),new Point(7,-7),new Point(7,2)});}
                else if(AccessibleName=="Выбор"){g.DrawPolygon(pen,new[]{new Point(-6,-9),new Point(8,1),new Point(1,2),new Point(-3,9)});}
                else{for(int y=-1;y<2;y++)for(int x=-1;x<2;x++)if((x+y)%2==0)g.FillRectangle(brush,x*6-2,y*6-2,4,4);else g.DrawRectangle(pen,x*6-2,y*6-2,3,3);}
            }g.Restore(state);
        }else TextRenderer.DrawText(g,glyph,glyph=="EN"?Theme.Font:glyphFont,r,fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
        if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-3,-3),fg,bg);
    }
    protected override void Dispose(bool disposing){if(disposing){timer.Dispose();glyphFont.Dispose();}base.Dispose(disposing);}
}
}
