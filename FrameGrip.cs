using System;
using System.Drawing;
using System.Windows.Forms;

namespace NeverScreen {
// Полая область пропускает мышь к инструментам рисования внутри рамки.
internal sealed class FrameGrip : Control {
    const int Pad=4;
    const int LeftEdge=1,RightEdge=2,TopEdge=4,BottomEdge=8;
    readonly Editor editor;
    readonly Rectangle limit;
    public event Action<Point,int> ResizeRequested;
    public FrameGrip(Editor editor,Rectangle limit){
        this.editor=editor;this.limit=limit;TabStop=false;
    }
    public void Align(){
        var r=editor.Frame;r.Inflate(Pad,Pad);
        bool sizeChanged=Size!=r.Size;Bounds=r;
        if(!sizeChanged)return;
        var ring=new Region(ClientRectangle);
        var hole=Rectangle.Inflate(ClientRectangle,-2*Pad,-2*Pad);
        if(hole.Width>0 && hole.Height>0)ring.Exclude(hole);
        // Только тонкая линия и ручки видимы; пустые участки прозрачны для отрисовки.
        var old=Region;Region=ring;if(old!=null)old.Dispose();Invalidate();
    }
    protected override void OnPaintBackground(PaintEventArgs e){using(var brush=new SolidBrush(Theme.Panel))e.Graphics.FillRectangle(brush,ClientRectangle);}
    protected override void OnPaint(PaintEventArgs e){
        int x=Pad-1,y=Pad-1,w=Width-2*Pad+1,h=Height-2*Pad+1;
        e.Graphics.DrawRectangle(Pens.Wheat,x,y,w,h);
        foreach(int px in new[]{x,x+w/2,x+w})foreach(int py in new[]{y,y+h/2,y+h}){
            if(px==x+w/2 && py==y+h/2)continue;
            e.Graphics.FillRectangle(Brushes.Wheat,px-3,py-3,7,7);e.Graphics.DrawRectangle(Pens.DimGray,px-3,py-3,7,7);
        }
    }
    int Hit(Point p){
        int x=p.X<2*Pad || p.X>=Width-2*Pad?(p.X<Width/2?LeftEdge:RightEdge):0;
        int y=p.Y<2*Pad || p.Y>=Height-2*Pad?(p.Y<Height/2?TopEdge:BottomEdge):0;
        return x|y;
    }
    static Cursor Shape(int hit){
        if(hit==LeftEdge || hit==RightEdge)return Cursors.SizeWE;
        if(hit==TopEdge || hit==BottomEdge)return Cursors.SizeNS;
        return hit==(LeftEdge|TopEdge)||hit==(RightEdge|BottomEdge)?Cursors.SizeNWSE:Cursors.SizeNESW;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        int edges=Hit(e.Location);
        if(edges!=0 && ResizeRequested!=null)ResizeRequested(PointToScreen(e.Location),edges);
    }
    protected override void OnMouseMove(MouseEventArgs e){Cursor=Shape(Hit(e.Location));}
    public Rectangle ResizeBounds(Rectangle original,int edges,int dx,int dy){
        int l=original.Left,t=original.Top,r=original.Right,b=original.Bottom;
        if((edges&LeftEdge)!=0)l=Math.Max(limit.Left,Math.Min(r-1,l+dx));
        if((edges&RightEdge)!=0)r=Math.Min(limit.Right,Math.Max(l+1,r+dx));
        if((edges&TopEdge)!=0)t=Math.Max(limit.Top,Math.Min(b-1,t+dy));
        if((edges&BottomEdge)!=0)b=Math.Min(limit.Bottom,Math.Max(t+1,b+dy));
        return Rectangle.FromLTRB(l,t,r,b);
    }
}
}
