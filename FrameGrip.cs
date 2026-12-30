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
    Rectangle original;
    Point start;
    int edges;
    readonly Timer updateTimer=new Timer{Interval=16};
    Rectangle pendingFrame;
    public bool Dragging {get{return edges!=0;}}
    public FrameGrip(Editor editor,Rectangle limit){
        this.editor=editor;this.limit=limit;TabStop=false;
        updateTimer.Tick+=delegate{updateTimer.Stop();editor.PreviewFrame(pendingFrame);};
    }
    protected override void Dispose(bool disposing){if(disposing)updateTimer.Dispose();base.Dispose(disposing);}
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
        edges=Hit(e.Location);if(edges==0)return;
        original=editor.Frame;pendingFrame=original;start=PointToScreen(e.Location);Cursor=Shape(edges);editor.BeginResizeFrame();Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(!Dragging){Cursor=Shape(Hit(e.Location));return;}
        var p=PointToScreen(e.Location);int dx=p.X-start.X,dy=p.Y-start.Y;
        int l=original.Left,t=original.Top,r=original.Right,b=original.Bottom;
        if((edges&LeftEdge)!=0)l=Math.Max(limit.Left,Math.Min(r-1,l+dx));
        if((edges&RightEdge)!=0)r=Math.Min(limit.Right,Math.Max(l+1,r+dx));
        if((edges&TopEdge)!=0)t=Math.Max(limit.Top,Math.Min(b-1,t+dy));
        if((edges&BottomEdge)!=0)b=Math.Min(limit.Bottom,Math.Max(t+1,b+dy));
        pendingFrame=Rectangle.FromLTRB(l,t,r,b);
        if(!updateTimer.Enabled)updateTimer.Start();
    }
    protected override void OnMouseUp(MouseEventArgs e){if(Dragging&&e.Button==MouseButtons.Left){OnMouseMove(e);Finish(true);}}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(Dragging&&!Capture)Finish(false);}
    public void Finish(bool commit){
        updateTimer.Stop();
        if(commit)editor.PreviewFrame(pendingFrame);
        edges=0;Capture=false;editor.EndResizeFrame(commit);
    }
}
}
