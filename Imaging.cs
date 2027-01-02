using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NeverScreen {
internal static class Pixels {
    public static Bitmap Cut(Bitmap image, Rectangle area) {
        return image.Clone(area, PixelFormat.Format32bppArgb);
    }
    // Каждая ячейка получает средний цвет исходных пикселей. Крайние неполные ячейки тоже учитываются.
    public static Bitmap Mosaic(Bitmap source,int block) {
        var image=Cut(source,new Rectangle(Point.Empty,source.Size));
        var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try {
            var data=new byte[bits.Stride*bits.Height];Marshal.Copy(bits.Scan0,data,0,data.Length);
            for(int y=0;y<bits.Height;y+=block)for(int x=0;x<bits.Width;x+=block){
                int bottom=Math.Min(y+block,bits.Height),right=Math.Min(x+block,bits.Width);
                int blue=0,green=0,red=0,count=(bottom-y)*(right-x);
                for(int row=y;row<bottom;row++)for(int col=x;col<right;col++){
                    int i=row*bits.Stride+col*4;blue+=data[i];green+=data[i+1];red+=data[i+2];
                }
                for(int row=y;row<bottom;row++)for(int col=x;col<right;col++){
                    int i=row*bits.Stride+col*4;data[i]=(byte)(blue/count);data[i+1]=(byte)(green/count);data[i+2]=(byte)(red/count);
                }
            }
            Marshal.Copy(data,0,bits.Scan0,data.Length);
        } finally {image.UnlockBits(bits);}
        return image;
    }
    // Скользящее среднее по двум осям. Радиус задаётся в пикселях оригинала.
    public static void Blur(Bitmap image) {
        int w=image.Width,h=image.Height;
        var bits=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try {
            byte[] data=new byte[bits.Stride*h], temp=new byte[data.Length];
            Marshal.Copy(bits.Scan0,data,0,data.Length);
            Pass(data,temp,h,w,bits.Stride,4);
            Pass(temp,data,w,h,4,bits.Stride);
            Marshal.Copy(data,0,bits.Scan0,data.Length);
        } finally { image.UnlockBits(bits); }
    }
    static void Pass(byte[] src,byte[] dst,int lines,int length,int lineStep,int step) {
        const int radius=10;
        for(int line=0;line<lines;line++) for(int c=0;c<4;c++) {
            int start=line*lineStep+c,sum=0;
            for(int j=-radius;j<=radius;j++) sum+=src[start+Math.Min(length-1,Math.Max(0,j))*step];
            for(int j=0;j<length;j++) {
                dst[start+j*step]=(byte)(sum/(2*radius+1));
                sum+=src[start+Math.Min(length-1,j+radius+1)*step]-src[start+Math.Max(0,j-radius)*step];
            }
        }
    }
    public static void ClipboardWrite(Bitmap b) {
        // CF_DIB начинается с BITMAPINFOHEADER, без 14-байтового заголовка файла.
        using(var rgb=new Bitmap(b.Width,b.Height,PixelFormat.Format24bppRgb))
        using(var g=Graphics.FromImage(rgb))
        using(var bmp=new MemoryStream())
        using(var png=new MemoryStream()) {
            g.DrawImageUnscaled(b,0,0);
            rgb.Save(bmp,ImageFormat.Bmp); b.Save(png,ImageFormat.Png);
            byte[] bytes=bmp.ToArray();
            using(var dib=new MemoryStream(bytes,14,bytes.Length-14,false,true)) {
                png.Position=0;
                var obj=new DataObject(); obj.SetData(DataFormats.Dib,false,dib); obj.SetData("PNG",false,png);
                Clipboard.SetDataObject(obj,true,8,35);
            }
        }
    }
    public static Bitmap ClipboardRead() {
        var obj=Clipboard.GetDataObject();
        if(obj==null) return null;
        var png=obj.GetData("PNG") as Stream;
        if(png!=null) { using(png) { if(png.CanSeek) png.Position=0; using(var img=Image.FromStream(png)) return new Bitmap(img); } }
        using(var img=Clipboard.GetImage()) { if(img!=null) return new Bitmap(img); }
        var files=Clipboard.GetFileDropList();
        if(files.Count==1 && File.Exists(files[0])) using(var img=Image.FromFile(files[0])) return new Bitmap(img);
        return null;
    }
}
internal class Layer {
    public string Kind,Text;
    public Color Ink;
    public float Width,Angle,Scale=1;
    public float TextSize=26;
    public RectangleF Box;
    public Bitmap Image,MosaicSource;
    public int BlockSize;
    public List<PointF> Points;
    public Layer Copy() { return (Layer)MemberwiseClone(); }
    public Matrix Transform() {
        var m=new Matrix(); m.Translate(Box.X+Box.Width/2,Box.Y+Box.Height/2);
        m.Rotate(Angle); m.Scale(Scale,Scale); m.Translate(-Box.Width/2,-Box.Height/2); return m;
    }
    public bool Hit(PointF p) {
        using(var m=Transform()) {
            m.Invert(); var pts=new[]{p}; m.TransformPoints(pts);
              if(Kind=="Перевод"){
                  int x=(int)Math.Floor(pts[0].X),y=(int)Math.Floor(pts[0].Y);
                  return x>=0 && y>=0 && x<Image.Width && y<Image.Height && Image.GetPixel(x,y).A!=0;
              }
            if((Kind=="Стрелка"||Kind=="Линия"||Kind=="Кисть") && Points!=null && Points.Count>1){
                using(var path=new GraphicsPath())using(var pen=new Pen(Color.Black,Math.Max(Width,10/Scale))){
                    path.AddLines(Points.ToArray());return path.IsOutlineVisible(pts[0],pen);
                }
            }
            var r=new RectangleF(0,0,Box.Width,Box.Height); r.Inflate(4/Scale,4/Scale); return r.Contains(pts[0]);
        }
    }
    public void Draw(Graphics g,bool outline) {
        var saved=g.Save();
        using(var m=Transform()) g.MultiplyTransform(m);
        float w=Box.Width,h=Box.Height;
        if(outline) {
            using(var pen=new Pen(Color.DeepSkyBlue,1/Scale)) { pen.DashStyle=DashStyle.Dash; g.DrawRectangle(pen,0,0,w,h); }
        } else if(Image!=null) {
            var state=g.Save();
            if(Scale==1 && Angle==0) g.DrawImageUnscaled(Image,0,0);
            else { g.InterpolationMode=InterpolationMode.HighQualityBicubic; g.DrawImage(Image,new RectangleF(0,0,w,h),new RectangleF(0,0,Image.Width,Image.Height),GraphicsUnit.Pixel); }
            g.Restore(state);
        } else using(var pen=new Pen(Ink,Width)) using(var brush=new SolidBrush(Ink)) {
            pen.StartCap=pen.EndCap=LineCap.Round; pen.LineJoin=LineJoin.Round;
            if(Kind=="Прямоугольник") g.DrawRectangle(pen,0,0,w,h);
            else if(Kind=="Текст") using(var font=new Font("Segoe UI",TextSize,GraphicsUnit.Pixel)) g.DrawString(Text,font,brush,0,0,StringFormat.GenericTypographic);
            else if(Points!=null && Points.Count>1) {
                if(Kind=="Стрелка") using(var cap=new AdjustableArrowCap(4,5,true)) { pen.CustomEndCap=cap; g.DrawLines(pen,Points.ToArray()); }
                else g.DrawLines(pen,Points.ToArray());
            } else g.FillEllipse(brush,-Width/2,-Width/2,Width,Width);
        }
        g.Restore(saved);
    }
}
internal class Scene {
    public Bitmap Background;
    public Rectangle Frame;
    public List<Layer> Layers=new List<Layer>();
    // Снимки истории разделяют неизменяемые растры. При перемещении заменяется только объект слоя.
    public Scene Copy() { var s=(Scene)MemberwiseClone(); s.Layers=new List<Layer>(Layers); return s; }
    public void Draw(Graphics g) {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var visible=Rectangle.Intersect(Frame,Rectangle.FromLTRB(
            (int)Math.Floor(g.ClipBounds.Left)-1,(int)Math.Floor(g.ClipBounds.Top)-1,
            (int)Math.Ceiling(g.ClipBounds.Right)+1,(int)Math.Ceiling(g.ClipBounds.Bottom)+1));
        if(visible.Width<=0 || visible.Height<=0)return;
        g.DrawImage(Background,visible,visible,GraphicsUnit.Pixel);
        foreach(var layer in Layers) layer.Draw(g,false);
    }
    public Bitmap Render(Rectangle r) {
        // Берём пиксели фона напрямую, затем рисуем поверх только правки.
        var b=Pixels.Cut(Background,r);
        using(var g=Graphics.FromImage(b)) {
            g.TranslateTransform(-r.X,-r.Y); g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            foreach(var layer in Layers)layer.Draw(g,false);
        } return b;
    }
}
}
