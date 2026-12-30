using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace NeverScreen {
internal class Surface : Control {
    public Surface() { DoubleBuffered=true; ResizeRedraw=true; TabStop=true; }
}
internal class Editor : UserControl {
    Scene scene;
    readonly Stack<Scene> undo=new Stack<Scene>(),redo=new Stack<Scene>();
    readonly List<Bitmap> owned=new List<Bitmap>();
    static Bitmap shelf;
    readonly Surface canvas=new Surface();
    public readonly FlowLayoutPanel Tools=new FlowLayoutPanel();
    public Rectangle Frame {get{return scene.Frame;}}
    public event Action FrameChanged,Reselect;
    public event Action TranslateSelection;
    System.Threading.CancellationTokenSource inlineJob;
    string lastTranslation;
    readonly Label translationStatus=new Label{AutoSize=true,MaximumSize=new Size(410,0),BackColor=Theme.Panel,ForeColor=Color.Wheat,Padding=new Padding(8,4,8,4),Visible=false};
    void Status(string text){
        if(IsDisposed || Parent==null)return;
        if(translationStatus.Parent==null)Parent.Controls.Add(translationStatus);
        translationStatus.Text=text;
        var area=Parent.RectangleToClient(Screen.FromControl(Tools).Bounds);
        var size=translationStatus.GetPreferredSize(new Size(410,0));
        int y=Tools.Bottom+3;
        if(y+size.Height>area.Bottom)y=Tools.Top-size.Height-3;
        translationStatus.Location=new Point(Math.Max(area.Left,Math.Min(Tools.Right-size.Width,area.Right-size.Width)),Math.Max(area.Top,y));
        translationStatus.Show();translationStatus.BringToFront();
    }
    public void CancelTranslation(){translationStatus.Hide();if(inlineJob!=null)inlineJob.Cancel();}
    async void TranslateInPlace(){
        if(inlineJob!=null){Notify("Перевод выполняется…");return;}
        var job=new System.Threading.CancellationTokenSource();inlineJob=job;
        var token=job.Token;var original=scene;var frame=Frame;
        try{
            Status("Распознавание английского текста…");
            using(var src=scene.Render(frame)){
                var lines=await System.Threading.Tasks.Task.Run(()=>Translator.Lines(src,token),token);
                var translated=new List<string>();
                string problem=null;
                lines=lines.Where(l=>System.Text.RegularExpressions.Regex.IsMatch(l.Text,"[A-Za-z]")).ToList();
                var paragraphs=Translator.Paragraphs(lines);
                using(var overlay=new Bitmap(src.Width,src.Height)){
                    var requests=new Dictionary<string,System.Threading.Tasks.Task<Tuple<string,Exception>>>();
                    for(int offset=0;offset<paragraphs.Count;offset+=3){
                        var batch=paragraphs.Skip(offset).Take(3).ToArray();
                        Status("Перевод блоков "+(offset+1)+"–"+(offset+batch.Length)+" из "+paragraphs.Count+"…");
                        var jobs=batch.Select(paragraph=>{
                            var source=string.Join(" ",paragraph.Select(l=>l.Text));
                            System.Threading.Tasks.Task<Tuple<string,Exception>> request;
                            if(!requests.TryGetValue(source,out request)){request=TranslateBlock(source,token);requests[source]=request;}
                            return request;
                        }).ToArray();
                        var results=await System.Threading.Tasks.Task.WhenAll(jobs);
                        for(int i=0;i<batch.Length;i++){
                        token.ThrowIfCancellationRequested();
                        if(results[i].Item2!=null){problem=Translator.ErrorText(results[i].Item2);continue;}
                        string text=results[i].Item1;
                        using(var g=Graphics.FromImage(overlay))Translator.DrawParagraph(g,src,batch[i],text);
                        translated.Add(text);
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    if(!ReferenceEquals(scene,original)||dragging){Status("Выделение изменилось. Нажмите EN ещё раз.");return;}
                    if(translated.Count==0){Status(problem??"Английский текст не найден. Выделите текст с небольшим полем и нажмите EN.");return;}
                    var layer=(Bitmap)overlay.Clone();owned.Add(layer);
                    AddLayer(new Layer{Kind="Перевод",Image=layer,Box=frame});
                    selected=-1;lastTranslation=string.Join(Environment.NewLine,translated);
                    if(problem==null)translationStatus.Hide();
                    else Status("Переведено абзацев: "+translated.Count+" из "+paragraphs.Count+". "+problem);
                }
            }
        }catch(Exception ex){if(!token.IsCancellationRequested)Status(Translator.ErrorText(ex));}
        finally{inlineJob=null;job.Dispose();}
    }
    static async System.Threading.Tasks.Task<Tuple<string,Exception>> TranslateBlock(string source,System.Threading.CancellationToken token){
        try{return Tuple.Create(await Translator.Translate(source,token),(Exception)null);}
        catch(Exception ex){return Tuple.Create((string)null,ex);}
    }
    public Bitmap TranslationImage(){return scene.Render(Frame);}
    readonly ToolTip hints=new ToolTip();
    readonly ContextMenuStrip more=new ContextMenuStrip();
    readonly List<ToolButton> modes=new List<ToolButton>();
    int weight=4;
    int arrowWeight=2;
    static int nextBlock=12;
    float viewScale=1, scrollX, scrollY;
    bool panning;
    Point panPoint;
    string mode="Выбор";
    Color ink=Color.FromArgb(234,67,93);
    Color textInk=Color.White;
    int textSize=26;
    TextBox textInput;
    Point textOrigin;
    public bool EditingText {get{return textInput!=null && textInput.Focused;}}
    int selected=-1;
    Rectangle region;
    Point start,end;
    List<PointF> path;
    Layer moving;
    bool dragging;
    bool movingFrame;
    Point frameMouseStart;
    Rectangle frameStart;
    Rectangle pendingMove;
    readonly Timer moveTimer=new Timer{Interval=16};
    float zoom,ox,oy;
    Scene beforeResize;
    public void BeginResizeFrame(){beforeResize=scene;scene=scene.Copy();}
    public void PreviewFrame(Rectangle r){if(scene.Frame!=r){scene.Frame=r;UpdateFrame();}}
    public void EndResizeFrame(bool commit){
        if(commit && beforeResize.Frame!=scene.Frame){undo.Push(beforeResize);redo.Clear();region=Rectangle.Empty;}
        else scene=beforeResize;
        beforeResize=null;UpdateFrame();
    }
    public Editor(Bitmap capture,Rectangle frame) {
        scene=new Scene{Background=capture,Frame=frame};
        moveTimer.Tick+=delegate{moveTimer.Stop();if(movingFrame)PreviewFrame(pendingMove);};
        AutoScaleMode=AutoScaleMode.None; Font=Theme.Font;
        var bar=Tools;bar.WrapContents=false;bar.AutoSize=true;bar.AutoSizeMode=AutoSizeMode.GrowAndShrink;
        Add(bar,"\uE7C3","Выделить заново · R",delegate{if(Reselect!=null)Reselect();});
        bar.Padding=new Padding(3);bar.BackColor=Theme.Panel;bar.Cursor=Cursors.Default;
        ModeButton(bar,"Выбор","\uE8B0");ModeButton(bar,"Кисть","\uE70F");ModeButton(bar,"Стрелка","\uE8BB"); 
        ModeButton(bar,"Текст","\uE8D2");ModeButton(bar,"Пикселизация","\uE80A");ModeButton(bar,"Обрезка","\uE7A8");
        ToolButton extra=null;
        extra=Add(bar,"\uE712","Дополнительные инструменты",delegate{ShowTools(extra);});
        Add(bar,"\uE7A7","Отменить · Ctrl+Z",delegate{History(undo,redo);});
        Add(bar,"\uE74E","Сохранить PNG · Ctrl+S",Save);
        Add(bar,"EN","Заменить английский текст русским · перевод через MyMemory",TranslateInPlace);
        Add(bar,"\uE8C8","Скопировать снимок и закрыть · Ctrl+C",CopyClose,true);
        canvas.Dock=DockStyle.Fill;Controls.Add(canvas);
        canvas.Paint+=PaintCanvas; canvas.MouseDown+=Down; canvas.MouseMove+=MoveMouse; canvas.MouseUp+=Up;
        canvas.MouseWheel+=delegate(object sender,MouseEventArgs e){
            if(dragging)return;
            if((ModifierKeys&Keys.Control)!=0){SetZoom(e.Delta>0?(zoom<1?1:Math.Min(8,zoom*2)):(zoom<=1?0:zoom/2));return;}
            if((ModifierKeys&Keys.Shift)!=0) scrollX-=e.Delta;else scrollY-=e.Delta;canvas.Invalidate();
        };
        SetMode(mode);
    }
    protected override void Dispose(bool disposing) {
        if(disposing){moveTimer.Dispose();CancelTranslation();translationStatus.Dispose();hints.Dispose();more.Dispose();Tools.Dispose();foreach(var b in owned)b.Dispose();}
        base.Dispose(disposing);
    }
    void Notify(string message){if(Tools.Visible)hints.Show(message,Tools,new Point(2,Tools.Height+2),1800);}
    void UpdateFrame(){SetZoom(1);if(FrameChanged!=null)FrameChanged();}

    ToolButton Add(Control c,string glyph,string label,Action action,bool primary=false) {
        var b=new ToolButton(glyph,label,primary);hints.SetToolTip(b,label);b.Click+=delegate{Guard(action);};c.Controls.Add(b);return b;
    }
    void ModeButton(Control c,string label,string glyph){
        ToolButton button=null;
        button=Add(c,glyph,label,delegate{
            if(label=="Пикселизация" && (mode==label || SelectedMosaic())){
                SetMode(label);ShowStrength(button);
            } else if(label=="Текст" && mode==label){
                ShowTextSettings(button);
            } else if(label=="Стрелка" && mode==label){
                ShowArrowWidth(button);
            } else SetMode(label);
        });
        if(label=="Пикселизация")hints.SetToolTip(button,"Пикселизация · нажмите ещё раз для выбора силы");
        if(label=="Текст")hints.SetToolTip(button,"Текст · повторное нажатие меняет размер и цвет");
        if(label=="Стрелка")hints.SetToolTip(button,"Стрелка · повторное нажатие меняет толщину");
        modes.Add(button);
    }
    void ShowTextSettings(Control button){
        CommitText();
        var menu=new ContextMenuStrip{Font=Theme.Font,BackColor=Theme.Panel,ForeColor=Color.WhiteSmoke,Renderer=new MenuStyle()};
        var sizes=new ToolStripMenuItem("Размер текста");menu.Items.Add(sizes);
        foreach(int size in new[]{14,18,22,26,32,40,52,68}){
            int n=size;var item=new ToolStripMenuItem(n+" px"){Checked=textSize==n};item.Click+=delegate{textSize=n;};sizes.DropDownItems.Add(item);
        }
        var colors=new ToolStripMenuItem("Цвет текста");menu.Items.Add(colors);
        foreach(var choice in new[]{Tuple.Create("Белый",Color.White),Tuple.Create("Чёрный",Color.Black),Tuple.Create("Красный",Color.FromArgb(234,67,93)),Tuple.Create("Жёлтый",Color.Gold)}){
            var c=choice;var item=new ToolStripMenuItem(c.Item1){Checked=textInk.ToArgb()==c.Item2.ToArgb()};item.Click+=delegate{textInk=c.Item2;};colors.DropDownItems.Add(item);
        }
        colors.DropDownItems.Add("Другой цвет…",null,delegate{using(var d=new ColorDialog{Color=textInk})if(d.ShowDialog(this)==DialogResult.OK)textInk=d.Color;});
        menu.Closed+=delegate{BeginInvoke((Action)delegate{menu.Dispose();});};
        menu.Show(button,new Point(0,button.Height));
    }
    void StartText(Point origin){
        CommitText();Fit();textOrigin=origin;
        // Системное поле принимает ввод и IME за пределами холста; текст рисуется поверх снимка.
        textInput=new TextBox{Multiline=true,AcceptsReturn=true,BorderStyle=BorderStyle.None,
            Location=new Point(-100,-100),Size=new Size(2,2)};
        canvas.Controls.Add(textInput);textInput.BringToFront();
        textInput.TextChanged+=delegate{canvas.Invalidate();};
        textInput.KeyUp+=delegate{canvas.Invalidate();};
        textInput.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.Enter&&!e.Shift){e.SuppressKeyPress=true;CommitText();}
            else if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;CancelText();}
        };
        textInput.LostFocus+=delegate{CommitText();};
        textInput.Focus();
    }
    void CancelText(){
        if(textInput==null)return;
        var input=textInput;textInput=null;canvas.Controls.Remove(input);input.Dispose();canvas.Focus();canvas.Invalidate();
    }
    void CommitText(){
        if(textInput==null)return;
        string value=textInput.Text;var origin=textOrigin;CancelText();
        if(string.IsNullOrWhiteSpace(value))return;
        using(var g=canvas.CreateGraphics())using(var font=new Font("Segoe UI",textSize,GraphicsUnit.Pixel)){
            var measured=g.MeasureString(value,font,10000,StringFormat.GenericTypographic);
            AddLayer(new Layer{Kind="Текст",Text=value,Ink=textInk,TextSize=textSize,Box=new RectangleF(origin,new SizeF(measured.Width+4,measured.Height+4))});
        }
    }
    void ShowArrowWidth(Control button){
        var menu=new ContextMenuStrip{Font=Theme.Font,BackColor=Theme.Panel,ForeColor=Color.WhiteSmoke,Renderer=new MenuStyle()};
        foreach(int width in new[]{1,2,3,4,6}){
            int value=width;var item=new ToolStripMenuItem(width+" px"){Checked=arrowWeight==width};
            item.Click+=delegate{arrowWeight=value;};menu.Items.Add(item);
        }
        menu.Closed+=delegate{BeginInvoke((Action)delegate{menu.Dispose();});};
        menu.Show(button,new Point(0,button.Height));
    }
    bool SelectedMosaic(){return selected>=0 && scene.Layers[selected].MosaicSource!=null;}
    void ShowStrength(Control button){
        var menu=new ContextMenuStrip{Font=Theme.Font,BackColor=Theme.Panel,ForeColor=Color.WhiteSmoke,Renderer=new MenuStyle()};
        int current=SelectedMosaic()?scene.Layers[selected].BlockSize:nextBlock;
        int[] sizes={5,12,28};string[] labels={"Слабая","Средняя","Сильная"};
        for(int i=0;i<sizes.Length;i++){
            int size=sizes[i];var item=new ToolStripMenuItem(labels[i]+"   ·   "+size+" px"){Checked=current==size};
            item.Click+=delegate{Guard(delegate{SetStrength(size);});};menu.Items.Add(item);
        }
        menu.Closed+=delegate{BeginInvoke((Action)delegate{menu.Dispose();});};
        menu.Show(button,new Point(0,button.Height));
    }
    void SetStrength(int size){
        nextBlock=size;
        if(!SelectedMosaic() || scene.Layers[selected].BlockSize==size)return;
        var layer=scene.Layers[selected].Copy();
        layer.Image=Pixels.Mosaic(layer.MosaicSource,size);owned.Add(layer.Image);layer.BlockSize=size;
        Change();scene.Layers[selected]=layer;canvas.Invalidate();
    }
    void Entry(ToolStripItemCollection menu,string label,Action action){
        menu.Add(label,null,delegate{Guard(action);});
    }
    void ShowTools(Control anchor){
        foreach(var old in more.Items.Cast<ToolStripItem>().ToArray())old.Dispose();
        more.Font=Theme.Font;more.BackColor=Theme.Panel;more.ForeColor=Color.White;more.Renderer=new MenuStyle();
        if(lastTranslation!=null)Entry(more.Items,"Скопировать текст перевода",delegate{Clipboard.SetText(lastTranslation);});
        Entry(more.Items,"Перевести в карточке",delegate{if(TranslateSelection!=null)TranslateSelection();});
        foreach(string name in new[]{"Область","Линия","Прямоугольник","Размытие"}){string n=name;Entry(more.Items,n,delegate{SetMode(n);});}
        Entry(more.Items,"Цвет штриха…",delegate{using(var d=new ColorDialog{Color=ink})if(d.ShowDialog(this)==DialogResult.OK)ink=d.Color;});
        var width=new ToolStripMenuItem("Толщина штриха");more.Items.Add(width);
        foreach(int size in new[]{2,4,8,16}){int n=size;Entry(width.DropDownItems,n+" px",delegate{weight=n;});((ToolStripMenuItem)width.DropDownItems[width.DropDownItems.Count-1]).Checked=n==weight;}
        more.Items.Add(new ToolStripSeparator());
        Entry(more.Items,"Вставить файл…",OpenImage);Entry(more.Items,"Скопировать фрагмент · Ctrl+Shift+C",CopyShelf);
        Entry(more.Items,"Из буфера редактора · Ctrl+Shift+V",PasteShelf);
        if(selected>=0){
            var obj=new ToolStripMenuItem("Выбранный объект");more.Items.Add(obj);
            Entry(obj.DropDownItems,"Увеличить",delegate{Transform(1.15f,0);});Entry(obj.DropDownItems,"Уменьшить",delegate{Transform(1/1.15f,0);});
            Entry(obj.DropDownItems,"Повернуть влево",delegate{Transform(1,-15);});Entry(obj.DropDownItems,"Повернуть вправо",delegate{Transform(1,15);});
        }
        Entry(more.Items,"Повторить · Ctrl+Y",delegate{History(redo,undo);});
        more.Show(anchor,new Point(0,anchor.Height));
    }
    void SetZoom(float factor){viewScale=factor;scrollX=scrollY=0;canvas.Invalidate();}
    void Guard(Action action) { try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,"NeverScreen");} }
    void SetMode(string name) {
        CommitText();
        mode=name; region=Rectangle.Empty; foreach(var b in modes) b.Active=b.AccessibleName==mode;
        canvas.Cursor=name=="Выбор"?Cursors.Default:Cursors.Cross;
        canvas.Invalidate();
    }
    void Change() { undo.Push(scene); redo.Clear(); scene=scene.Copy(); }
    void History(Stack<Scene> from,Stack<Scene> to) { if(from.Count==0)return; to.Push(scene); scene=from.Pop(); UpdateFrame(); selected=-1; region=Rectangle.Empty; canvas.Invalidate(); }
    void Fit() {
        var f=scene.Frame;
        zoom=viewScale==0?Math.Max(.001f,Math.Min(1,Math.Min((canvas.Width-20f)/f.Width,(canvas.Height-20f)/f.Height))):viewScale;
        float w=f.Width*zoom,h=f.Height*zoom;
        scrollX=Math.Max(0,Math.Min(scrollX,w-canvas.Width));scrollY=Math.Max(0,Math.Min(scrollY,h-canvas.Height));
        ox=(float)Math.Round(w<=canvas.Width?(canvas.Width-w)/2:-scrollX)-f.X*zoom;
        oy=(float)Math.Round(h<=canvas.Height?(canvas.Height-h)/2:-scrollY)-f.Y*zoom;
    }
    Point World(Point p,bool clamp) {
        Fit(); int x=(int)Math.Floor((p.X-ox)/zoom),y=(int)Math.Floor((p.Y-oy)/zoom);
        var f=scene.Frame; return clamp?new Point(Math.Max(f.Left,Math.Min(f.Right,x)),Math.Max(f.Top,Math.Min(f.Bottom,y))):new Point(x,y);
    }
    public static Rectangle Span(Point a,Point b) { return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y)); }
    void PaintCanvas(object sender,PaintEventArgs e) {
        Fit(); var g=e.Graphics; g.TranslateTransform(ox,oy); g.ScaleTransform(zoom,zoom); g.SetClip(scene.Frame);
        g.InterpolationMode=zoom>=1?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic; g.PixelOffsetMode=PixelOffsetMode.Half;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;scene.Draw(g);
        if(textInput!=null){
            using(var font=new Font("Segoe UI",textSize,GraphicsUnit.Pixel))using(var brush=new SolidBrush(textInk)){
                g.DrawString(textInput.Text,font,brush,textOrigin,StringFormat.GenericTypographic);
                string before=textInput.Text.Substring(0,textInput.SelectionStart);
                string[] lines=before.Replace("\r","").Split('\n');
                var lineSize=g.MeasureString(lines[lines.Length-1],font,10000,StringFormat.GenericTypographic);
                float lineHeight=font.GetHeight(g);
                float caretX=textOrigin.X+(lines[lines.Length-1].Length==0?0:lineSize.Width);
                float caretY=textOrigin.Y+(lines.Length-1)*lineHeight;
                using(var pen=new Pen(textInk,Math.Max(1,1/zoom)))g.DrawLine(pen,caretX,caretY,caretX,caretY+lineHeight);
            }
        }
        if(selected>=0) scene.Layers[selected].Draw(g,true);
        if(dragging && IsStroke()) MakeStroke().Draw(g,false);
        var r=dragging && !IsStroke() && mode!="Выбор"?Span(start,end):region;
        if(!r.IsEmpty) using(var pen=new Pen(Color.DeepSkyBlue,1/zoom)) { pen.DashStyle=DashStyle.Dash; g.DrawRectangle(pen,r); }
    }
    bool IsStroke() { return mode=="Кисть"||mode=="Линия"||mode=="Стрелка"||mode=="Прямоугольник"; }
    Layer MakeStroke() {
        var pts=mode=="Кисть"?path:new List<PointF>{start,end};
        float x=pts.Min(p=>p.X),y=pts.Min(p=>p.Y);
        return new Layer{Kind=mode,Ink=ink,Width=mode=="Стрелка"?arrowWeight:weight,Box=new RectangleF(x,y,pts.Max(p=>p.X)-x,pts.Max(p=>p.Y)-y),
            Points=pts.Select(p=>new PointF(p.X-x,p.Y-y)).ToList()};
    }
    void Down(object sender,MouseEventArgs e) {
        if(e.Button==MouseButtons.Middle && !dragging){panning=true;panPoint=e.Location;canvas.Capture=true;return;}
        if(e.Button!=MouseButtons.Left || panning)return;
        start=end=World(e.Location,false); if(!scene.Frame.Contains(start))return;
        canvas.Focus(); region=Rectangle.Empty; selected=-1;
        if(mode=="Текст") {
            StartText(start);return;
        }
        if(mode=="Выбор") {
            selected=scene.Layers.FindLastIndex(l=>l.Hit(start)); moving=selected>=0?scene.Layers[selected]:null;
            if(moving==null){movingFrame=true;frameMouseStart=canvas.PointToScreen(e.Location);frameStart=Frame;pendingMove=Frame;BeginResizeFrame();}
        }
        dragging=true; canvas.Capture=true; path=new List<PointF>{start}; canvas.Invalidate();
    }
    void MoveMouse(object sender,MouseEventArgs e) {
        if(panning){scrollX+=panPoint.X-e.X;scrollY+=panPoint.Y-e.Y;panPoint=e.Location;canvas.Invalidate();return;}
        if(movingFrame){
            var point=canvas.PointToScreen(e.Location);
            int x=Math.Max(0,Math.Min(scene.Background.Width-frameStart.Width,frameStart.X+point.X-frameMouseStart.X));
            int y=Math.Max(0,Math.Min(scene.Background.Height-frameStart.Height,frameStart.Y+point.Y-frameMouseStart.Y));
            pendingMove=new Rectangle(x,y,frameStart.Width,frameStart.Height);
            if(!moveTimer.Enabled)moveTimer.Start();return;
        }
        if(!dragging)return; end=World(e.Location,true);
        if(mode=="Кисть" && path[path.Count-1]!=(PointF)end) path.Add(end);
        if(mode=="Выбор" && moving!=null && start!=end) {
            if(Object.ReferenceEquals(scene.Layers[selected],moving)) { Change(); scene.Layers[selected]=moving.Copy(); }
            var l=scene.Layers[selected]; l.Box=moving.Box; l.Box.Offset(end.X-start.X,end.Y-start.Y);
        } else if(mode=="Выбор" && moving!=null && !Object.ReferenceEquals(scene.Layers[selected],moving)) scene.Layers[selected].Box=moving.Box;
        canvas.Invalidate();
    }
    void Up(object sender,MouseEventArgs e) {
        if(movingFrame && e.Button==MouseButtons.Left){MoveMouse(sender,e);moveTimer.Stop();PreviewFrame(pendingMove);movingFrame=false;dragging=false;canvas.Capture=false;EndResizeFrame(true);return;}
        if(panning && e.Button==MouseButtons.Middle){panning=false;canvas.Capture=false;return;}
        if(!dragging || e.Button!=MouseButtons.Left)return; MoveMouse(sender,e); dragging=false; canvas.Capture=false;
        var r=Span(start,end);
        Guard(delegate{
            if(IsStroke()) AddLayer(MakeStroke());
            else if(r.Width>0 && r.Height>0) {
                if(mode=="Область") region=r;
                if(mode=="Обрезка") { Change(); scene.Frame=r; UpdateFrame(); SetMode("Выбор"); }
                if(mode=="Размытие"||mode=="Пикселизация") Effect(r);
            }
        }); canvas.Invalidate();
    }
    void Effect(Rectangle r) {
        var b=scene.Render(r);owned.Add(b);
        var layer=new Layer{Kind=mode,Image=b,Box=r};
        if(mode=="Размытие") Pixels.Blur(b);
        else {layer.MosaicSource=b;layer.BlockSize=nextBlock;layer.Image=Pixels.Mosaic(b,nextBlock);owned.Add(layer.Image);}
        AddLayer(layer);
    }
    void AddLayer(Layer l) { Change(); scene.Layers.Add(l); selected=scene.Layers.Count-1; canvas.Invalidate(); }
    void Transform(float factor,float angle) {
        if(selected<0) { Notify("Выберите объект для изменения."); return; }
        Change(); var l=scene.Layers[selected].Copy(); l.Scale=Math.Max(.02f,Math.Min(32,l.Scale*factor)); l.Angle=(l.Angle+angle)%360; scene.Layers[selected]=l; canvas.Invalidate();
    }
    void Insert(Bitmap b) {
        if(b==null){Notify("В буфере обмена нет изображения.");return;}
        var f=scene.Frame; owned.Add(b); SetMode("Выбор");
        AddLayer(new Layer{Kind="Изображение",Image=b,Box=new RectangleF(f.X+(f.Width-b.Width)/2f,f.Y+(f.Height-b.Height)/2f,b.Width,b.Height),
            Scale=Math.Min(1,Math.Min((float)f.Width/b.Width,(float)f.Height/b.Height))});
    }
    void OpenImage() {
        using(var d=new OpenFileDialog{Filter="Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff|Все файлы|*.*"})
        if(d.ShowDialog(this)==DialogResult.OK) using(var img=Image.FromFile(d.FileName)) Insert(new Bitmap(img));
    }
    void CopyShelf() {
        Bitmap b;
        if(!region.IsEmpty) b=scene.Render(region);
        else if(selected>=0) {
            var l=scene.Layers[selected]; float pad=l.Image==null?l.Width*6+2:0;
            var p=new[]{new PointF(-pad,-pad),new PointF(l.Box.Width+pad,-pad),new PointF(-pad,l.Box.Height+pad),new PointF(l.Box.Width+pad,l.Box.Height+pad)};
            using(var m=l.Transform()) m.TransformPoints(p);
            int x=(int)Math.Floor(p.Min(t=>t.X)),y=(int)Math.Floor(p.Min(t=>t.Y));
            b=new Bitmap(Math.Max(1,(int)Math.Ceiling(p.Max(t=>t.X))-x),Math.Max(1,(int)Math.Ceiling(p.Max(t=>t.Y))-y));
            using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.TranslateTransform(-x,-y);l.Draw(g,false);}
        } else b=scene.Render(scene.Frame);
        if(shelf!=null)shelf.Dispose(); shelf=b; Pixels.ClipboardWrite(b); Notify("Скопировано в буфер редактора и Windows.");
    }
    void PasteShelf(){ if(shelf!=null) Insert((Bitmap)shelf.Clone()); else Notify("Буфер редактора пуст. Сначала нажмите Ctrl+Shift+C."); }
    void CopyFinal(){using(var b=scene.Render(scene.Frame)) Pixels.ClipboardWrite(b); Notify("Готово. Снимок скопирован в буфер Windows."); }
    void CopyClose(){using(var b=scene.Render(scene.Frame))Pixels.ClipboardWrite(b);FindForm().Close();}
    void Save(){using(var b=scene.Render(scene.Frame))Notify("Сохранено в "+Settings.Save(b));}
    public bool HandleShortcut(Keys key) {
        if(EditingText)return false;
        if(dragging)return false;
        Action a=null;
        switch(key) {
        case Keys.Tab:a=delegate{Tools.Visible=!Tools.Visible;canvas.Focus();};break;
        case Keys.Enter:a=CopyFinal;break; case Keys.Control|Keys.S:a=Save;break;
        case Keys.Control|Keys.C:a=CopyClose;break; case Keys.Control|Keys.Shift|Keys.C:a=CopyShelf;break; case Keys.Control|Keys.V:a=delegate{Insert(Pixels.ClipboardRead());};break;
        case Keys.Control|Keys.Shift|Keys.V:a=PasteShelf;break;
        case Keys.Control|Keys.Z:a=delegate{History(undo,redo);};break;
        case Keys.Control|Keys.Y:case Keys.Control|Keys.Shift|Keys.Z:a=delegate{History(redo,undo);};break;
        case Keys.Delete:if(selected>=0)a=delegate{Change();scene.Layers.RemoveAt(selected);selected=-1;canvas.Invalidate();};break;
        }
        if(a==null)return false; Guard(a); return true;
    }
}
}
