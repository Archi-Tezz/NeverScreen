using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:System.Reflection.AssemblyTitle("NeverScreen")]
[assembly:System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly:System.Reflection.AssemblyProduct("NeverScreen")]
[assembly:System.Reflection.AssemblyCompany("Archi x NeverMoreTeam")]
[assembly:System.Reflection.AssemblyCopyright("Archi x NeverMoreTeam")]
namespace NeverScreen {
internal static class Native {
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);
}
internal static class Theme {
    public static Color Panel=Color.FromArgb(33,29,39), ButtonColor=Color.FromArgb(57,47,63), Accent=Color.FromArgb(104,63,92);
    public static Font Font=new Font("Segoe UI",10);
    public static Icon Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    public static Button Button(string text,bool accent=false) {
        var b=new Button{Text=text,AutoSize=true,Height=32,Padding=new Padding(5,1,5,1),Font=Font,BackColor=accent?Accent:ButtonColor,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0; return b;
    }
    public static string Prompt(IWin32Window owner,string title,string label,string initial) {
        using(var f=new Form{Text=title,Icon=Icon,Font=Font,BackColor=Panel,ForeColor=Color.White,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(400,135),MinimizeBox=false,MaximizeBox=false}) {
            var input=new TextBox{Text=initial,Left=16,Top=43,Width=368};
            var ok=Button("Готово",true);ok.Location=new Point(300,85);ok.DialogResult=DialogResult.OK;
            f.Controls.AddRange(new Control[]{new Label{Text=label,Left=16,Top=14,AutoSize=true},input,ok}); f.AcceptButton=ok; f.ActiveControl=input;
            return f.ShowDialog(owner)==DialogResult.OK?input.Text:null;
        }
    }
}
internal static class Settings {
    const string Key=@"HKEY_CURRENT_USER\Software\NeverScreen";
    public static string Folder {get{return (string)Registry.GetValue(Key,"Folder",null)??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"NeverScreen");}}
    public static string Pattern {get{return (string)Registry.GetValue(Key,"Pattern",null)??"Снимок_{date}_{time}";}}
    static string Name(string pattern,DateTime now) {
        var name=pattern.Replace("{date}",now.ToString("yyyy-MM-dd")).Replace("{time}",now.ToString("HH-mm-ss"));
        if(String.IsNullOrWhiteSpace(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.Trim()!=name||name.EndsWith(".")||System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)) throw new ArgumentException("Введите допустимое имя файла Windows.");
        return name;
    }
    public static string Save(Bitmap b) {
        string folder=Folder,stem=Name(Pattern,DateTime.Now); Directory.CreateDirectory(folder);
        for(int i=0;;i++) {
            string path=Path.Combine(folder,stem+(i==0?"":"_"+i)+".png"); FileStream stream;
            try{stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);}catch(IOException){if(File.Exists(path))continue;throw;}
            try{using(stream)b.Save(stream,ImageFormat.Png);}catch{File.Delete(path);throw;}return path;
        }
    }
    public static void ChooseFolder(){using(var d=new FolderBrowserDialog{Description="Папка для снимков PNG",SelectedPath=Folder})if(d.ShowDialog()==DialogResult.OK)Registry.SetValue(Key,"Folder",d.SelectedPath);}
    public static void ChoosePattern() {
        string s=Theme.Prompt(null,"Имя файла PNG","Шаблон имени   ·   {date} — дата, {time} — время",Pattern);
        if(s!=null){Name(s,DateTime.Now);Registry.SetValue(Key,"Pattern",s);}
    }
}
internal class Overlay : Form {
    readonly Bitmap desktop;
    readonly Bitmap dimmed;
    Point anchor,tip; bool active,pendingSelection;
    Editor editor;
    bool replacing,oldToolsVisible;
    FrameGrip grip;
    TranslationCard translation;
    void HideTranslation(){if(translation!=null){translation.Dispose();translation=null;}}
    void ShowTranslation(){
        HideTranslation();
        translation=new TranslationCard();Controls.Add(translation);
        var bar=editor.Tools.Bounds;
        int x=Math.Max(monitor.Left,Math.Min(bar.Right-translation.Width,monitor.Right-translation.Width));
        int y=bar.Bottom+4;
        if(y+translation.Height>monitor.Bottom)y=Math.Max(monitor.Top,bar.Top-translation.Height-4);
        translation.Location=new Point(x,y);translation.BringToFront();translation.Run(editor.TranslationImage());
    }
    Rectangle monitor;
    public Overlay(Rectangle bounds,Bitmap b) {
        desktop=b;
        // Затемнение вычисляется один раз за захват, а не при каждом движении рамки.
        dimmed=new Bitmap(b.Width,b.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        using(var g=Graphics.FromImage(dimmed)){
            g.DrawImageUnscaled(b,0,0);
            using(var brush=new SolidBrush(Color.FromArgb(133,10,15,23)))g.FillRectangle(brush,0,0,b.Width,b.Height);
        }
        FormBorderStyle=FormBorderStyle.None; AutoScaleMode=AutoScaleMode.None; StartPosition=FormStartPosition.Manual;
        Bounds=bounds; TopMost=true; ShowInTaskbar=false; DoubleBuffered=true; Cursor=Cursors.Cross; KeyPreview=true;
    }
    // The editor buffers its own surface. Exclude child windows from background paints.
    protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.Style|=0x02000000;return cp;}}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void Dispose(bool disposing){if(disposing)dimmed.Dispose();base.Dispose(disposing);}
    protected override void OnShown(EventArgs e){base.OnShown(e);Native.SetForegroundWindow(Handle);Activate();Focus();}
    Rectangle SizeTag(Rectangle r) {
        var s=TextRenderer.MeasureText(r.Width+" × "+r.Height,Theme.Font);
        return new Rectangle(Math.Min(r.Left,Width-s.Width-12),Math.Max(0,r.Top-s.Height-7),s.Width+10,s.Height+6);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics; g.DrawImage(dimmed,e.ClipRectangle,e.ClipRectangle,GraphicsUnit.Pixel);
        if(movePreview){
            editor.DrawFramePreview(g,moveBounds);
            g.DrawRectangle(Pens.Wheat,moveBounds);
            if(resizeEdges!=0){
                using(var brush=new SolidBrush(Theme.Panel))g.FillRectangle(brush,resizeLabel);
                TextRenderer.DrawText(g,moveBounds.Width+" × "+moveBounds.Height+" px",Theme.Font,resizeLabel,Color.Wheat);
            }
            return;
        }
        if(editor!=null && !replacing){
            var border=editor.Bounds;border.Inflate(1,1);
            using(var pen=new Pen(Color.FromArgb(224,195,156)))g.DrawRectangle(pen,border.X,border.Y,border.Width-1,border.Height-1);
            return;
        }
        var r=Editor.Span(anchor,tip);
        if(active && r.Width>0 && r.Height>0) {
            var visible=Rectangle.Intersect(r,e.ClipRectangle);
            if(visible.Width>0 && visible.Height>0)g.DrawImage(desktop,visible,visible,GraphicsUnit.Pixel);
            g.DrawRectangle(Pens.Thistle,r);
            string size=r.Width+" × "+r.Height;
            var tag=SizeTag(r);
            using(var brush=new SolidBrush(Theme.Panel))g.FillRectangle(brush,tag);TextRenderer.DrawText(g,size,Theme.Font,tag,Color.White);
        } else {
            var screen=Screen.FromPoint(Cursor.Position).Bounds;
            var tag=new Rectangle(screen.Left-Left+20,screen.Top-Top+20,320,40);
            using(var brush=new SolidBrush(Theme.Panel))g.FillRectangle(brush,tag);TextRenderer.DrawText(g,"Выделите область   ·   Esc — отмена",Theme.Font,tag,Color.White);
        }
    }
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Right){Close();return;} if(e.Button==MouseButtons.Left){anchor=tip=e.Location;pendingSelection=editor!=null&&!replacing;active=!pendingSelection;Capture=true;Invalidate();}}
    protected override void OnMouseMove(MouseEventArgs e){
        if(movePending){UpdateMove(e.Location);return;}
        if(pendingSelection && (Math.Abs(e.X-anchor.X)>=SystemInformation.DragSize.Width/2 || Math.Abs(e.Y-anchor.Y)>=SystemInformation.DragSize.Height/2)){
            pendingSelection=false;BeginSelection();active=true;
        }
        if(active && tip!=e.Location){
            var before=Editor.Span(anchor,tip);
            tip=e.Location;
            var after=Editor.Span(anchor,tip);
            if(before.Width==0 || before.Height==0 || after.Width==0 || after.Height==0){Invalidate();return;}
            // Only the moving edges and the two size labels need repainting.
            var common=Rectangle.Intersect(before,after);
            common.Inflate(-2,-2);
            using(var dirty=new Region(Rectangle.Inflate(before,2,2))){
                dirty.Union(Rectangle.Inflate(after,2,2));
                if(common.Width>0 && common.Height>0)dirty.Exclude(common);
                dirty.Union(SizeTag(before));
                dirty.Union(SizeTag(after));
                Invalidate(dirty);
            }
        }
    }
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        if(movePending){UpdateMove(e.Location);FinishMove(true);return;}
        if(pendingSelection){pendingSelection=false;Capture=false;return;}
        if(!active)return;active=false;Capture=false;
        var r=Rectangle.Intersect(ClientRectangle,Editor.Span(anchor,e.Location));
        if(r.Width<1 || r.Height<1){Invalidate();return;}
        if(editor!=null){grip.Dispose();editor.Dispose();}replacing=false;
        monitor=RectangleToClient(Screen.FromPoint(PointToScreen(e.Location)).Bounds);
        editor=new Editor(desktop,r);grip=new FrameGrip(editor,ClientRectangle);
        Controls.Add(editor);Controls.Add(grip);grip.BringToFront();Controls.Add(editor.Tools);editor.Tools.BringToFront();
        editor.FrameChanged+=PositionEditor;editor.Reselect+=BeginSelection;editor.TranslateSelection+=ShowTranslation;
        editor.MoveFrameRequested+=StartMove;
        grip.ResizeRequested+=delegate(Point origin,int edges){
            StartMove(origin);resizeEdges=edges;Cursor=grip.Cursor;
            var size=TextRenderer.MeasureText("88888 × 88888 px",Theme.Font);
            size.Width+=12;size.Height+=6;
            var frame=editor.Frame;
            int y=frame.Top-size.Height-6;
            if(y<monitor.Top)y=Math.Min(monitor.Bottom-size.Height,frame.Bottom+6);
            resizeLabel=new Rectangle(Math.Max(monitor.Left,Math.Min(frame.Left,monitor.Right-size.Width)),y,size.Width,size.Height);
        };
        PositionEditor();editor.Select();Cursor=Cursors.Default;Invalidate();
    }
    bool movePending,movePreview,moveToolsVisible;
    int resizeEdges;
    Rectangle resizeLabel;
    Point moveOrigin;
    Rectangle moveBounds;
    void StartMove(Point screenPoint){
        resizeEdges=0;moveOrigin=PointToClient(screenPoint);moveBounds=editor.Frame;
        movePending=true;Capture=true;
    }
    void UpdateMove(Point p){
        var frame=editor.Frame;
        if(resizeEdges!=0)frame=grip.ResizeBounds(frame,resizeEdges,p.X-moveOrigin.X,p.Y-moveOrigin.Y);
        else {
        frame.X=Math.Max(0,Math.Min(ClientSize.Width-frame.Width,frame.X+p.X-moveOrigin.X));
        frame.Y=Math.Max(0,Math.Min(ClientSize.Height-frame.Height,frame.Y+p.Y-moveOrigin.Y));
        }
        if(frame==moveBounds)return;
        if(!movePreview){
            movePreview=true;moveToolsVisible=editor.Tools.Visible;
            editor.CancelTranslation();HideTranslation();
            editor.Hide();grip.Hide();editor.Tools.Hide();
        }
        if(resizeEdges!=0)Invalidate(resizeLabel);
        var old=moveBounds;moveBounds=frame;
        var common=Rectangle.Intersect(old,frame);common.Inflate(-2,-2);
        using(var dirty=new Region(Rectangle.Inflate(old,2,2))){
            dirty.Union(Rectangle.Inflate(frame,2,2));
            if(common.Width>0 && common.Height>0)dirty.Exclude(common);
            Invalidate(dirty);
        }
    }
    void FinishMove(bool commit){
        movePending=false;Capture=false;resizeEdges=0;Cursor=Cursors.Default;
        if(!movePreview)return;
        movePreview=false;
        if(commit && editor.Frame!=moveBounds){
            editor.BeginResizeFrame();editor.PreviewFrame(moveBounds);editor.EndResizeFrame(true);
        }
        editor.Show();grip.Show();editor.Tools.Visible=moveToolsVisible;editor.Select();Invalidate();
    }
    protected override void OnMouseCaptureChanged(EventArgs e){
        base.OnMouseCaptureChanged(e);
        if(movePending && !Capture)FinishMove(false);
    }
    void PositionEditor(){
        HideTranslation();
        var previous=editor.Bounds;
        var oldBar=editor.Tools.Bounds;
        var r=editor.Frame;editor.Bounds=r;grip.Align();
        var bar=editor.Tools;var size=bar.GetPreferredSize(Size.Empty);
        // Предпочитаем место снаружи рамки на мониторе, где пользователь отпустил мышь.
        const int gap=5;
        int x=Math.Max(monitor.Left,Math.Min(r.Right-size.Width,monitor.Right-size.Width));
        int y=r.Bottom+gap;
        if(y+size.Height>monitor.Bottom){
            y=r.Top-gap-size.Height;
            if(y<monitor.Top){
                y=Math.Max(monitor.Top,Math.Min(r.Top+gap,monitor.Bottom-size.Height));
                if(r.Right+gap+size.Width<=monitor.Right)x=r.Right+gap;
                else if(r.Left-gap-size.Width>=monitor.Left)x=r.Left-gap-size.Width;
            }
        }
        bar.Location=new Point(x,Math.Max(monitor.Top,Math.Min(y,monitor.Bottom-size.Height)));
        var changed=Rectangle.Union(Rectangle.Union(previous,r),Rectangle.Union(oldBar,bar.Bounds));
        changed.Inflate(18,45);Invalidate(changed);
    }
    void BeginSelection(){
        if(editor==null || replacing)return;
        editor.CancelTranslation();
        HideTranslation();
        oldToolsVisible=editor.Tools.Visible;replacing=true;editor.Hide();grip.Hide();editor.Tools.Hide();Cursor=Cursors.Cross;Focus();Invalidate();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(movePending){if(key==Keys.Escape)FinishMove(false);return true;}
        if(editor!=null && editor.EditingText)return base.ProcessCmdKey(ref msg,key);
        if(key==Keys.Escape && replacing){active=false;Capture=false;replacing=false;editor.Show();grip.Show();editor.Tools.Visible=oldToolsVisible;editor.Select();Cursor=Cursors.Default;Invalidate();return true;}
        if(key==Keys.R && editor!=null){BeginSelection();return true;}
        if(key==Keys.Escape){Close();return true;}
        if(editor!=null && !replacing && editor.HandleShortcut(key))return true;
        return base.ProcessCmdKey(ref msg,key);
    }
}
internal class Hotkeys : NativeWindow,IDisposable {
    delegate IntPtr KeyboardProc(int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int type,KeyboardProc callback,IntPtr module,uint thread);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,int message,IntPtr w,IntPtr l);
    IntPtr hook,target; KeyboardProc callback; bool held;
    public bool Primary,Backup; public bool Hooked { get {return hook!=IntPtr.Zero;} } readonly Action capture;
    public Hotkeys(Action action){capture=action;CreateHandle(new CreateParams());
        target=Handle;
        Primary=Native.RegisterHotKey(Handle,1,0x4000,0x2c);
        Backup=Native.RegisterHotKey(Handle,2,0x4003,0x77); // Ctrl+Alt+F8
        if(!Primary){callback=OnKeyboard;hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);}
    }
    // В резервном режиме реагируем только на VK_SNAPSHOT. Захват выполняет UI-поток после выхода из callback.
    IntPtr OnKeyboard(int code,IntPtr message,IntPtr data) {
        if(code>=0 && Marshal.ReadInt32(data)==0x2c) {
            int msg=message.ToInt32();
            if((msg==0x101||msg==0x105) && held){held=false;return new IntPtr(1);}
            if(msg==0x100 && GetAsyncKeyState(0x10)>=0 && GetAsyncKeyState(0x11)>=0 && GetAsyncKeyState(0x12)>=0 && GetAsyncKeyState(0x5b)>=0 && GetAsyncKeyState(0x5c)>=0){
                if(!held)PostMessage(target,0x8001,IntPtr.Zero,IntPtr.Zero);held=true;return new IntPtr(1);
            }
        }
        return CallNextHookEx(hook,code,message,data);
    }
    protected override void WndProc(ref Message m){if(m.Msg==0x312||m.Msg==0x8001)capture();else base.WndProc(ref m);}
    public void Dispose(){if(Hooked)UnhookWindowsHookEx(hook);Native.UnregisterHotKey(Handle,1);Native.UnregisterHotKey(Handle,2);DestroyHandle();}
}
internal class Tray : ApplicationContext {
    readonly NotifyIcon icon; readonly Hotkeys keys; readonly System.Windows.Forms.Timer timer;
    readonly EventWaitHandle ready;
    bool busy;
    public Tray(){
        timer=new System.Windows.Forms.Timer{Interval=160};timer.Tick+=delegate{timer.Stop();Capture();};
        keys=new Hotkeys(Request);
        var menu=new ContextMenuStrip{Font=new Font("Segoe UI",9),ShowImageMargin=false,BackColor=Theme.Panel,ForeColor=Color.WhiteSmoke,Padding=new Padding(2),Renderer=new MenuStyle()};
        var shot=Item(menu.Items,"Снять область",Request);
        shot.ShortcutKeyDisplayString=keys.Primary||keys.Hooked?"PrtScn":keys.Backup?"Ctrl+Alt+F8":"";
        var settings=new ToolStripMenuItem("Сохранение");menu.Items.Add(settings);
        settings.DropDown.BackColor=Theme.Panel;settings.DropDown.ForeColor=Color.WhiteSmoke;
        Item(settings.DropDownItems,"Папка…",Settings.ChooseFolder);
        Item(settings.DropDownItems,"Имя файла…",Settings.ChoosePattern);
        Item(menu.Items,"Выход",ExitThread);
        icon=new NotifyIcon{Icon=Theme.Icon,Text="NeverScreen · Archi x NeverMoreTeam",ContextMenuStrip=menu,Visible=true};
        icon.DoubleClick+=delegate{Request();};
        // Событие позволяет установщику проверить запуск и регистрацию клавиши.
        ready=new EventWaitHandle(true,EventResetMode.ManualReset,@"Local\NeverScreen.Ready."+ (keys.Primary?"PrintScreen":keys.Hooked?"Hook":keys.Backup?"Fallback":"Tray"));
    }
    static ToolStripMenuItem Item(ToolStripItemCollection items,string name,Action a){var i=new ToolStripMenuItem(name);items.Add(i);i.Padding=new Padding(4,2,4,2);i.Click+=delegate{try{a();}catch(Exception ex){MessageBox.Show(ex.Message,"NeverScreen");}};return i;}
    void Request(){if(!busy){busy=true;timer.Start();}}
    void Capture(){
        try {
            var bounds=SystemInformation.VirtualScreen;
            using(var desktop=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format24bppRgb)){
                using(var g=Graphics.FromImage(desktop))g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
                using(var overlay=new Overlay(bounds,desktop))overlay.ShowDialog();
            }
        }catch(Exception ex){MessageBox.Show(ex.Message,"Ошибка захвата");}finally{busy=false;}
    }
    protected override void ExitThreadCore(){ready.Dispose();timer.Dispose();keys.Dispose();icon.Visible=false;icon.Dispose();base.ExitThreadCore();}
}
internal class MenuStyle : ToolStripProfessionalRenderer {
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
        using(var b=new SolidBrush(e.Item.Selected?Theme.Accent:Theme.Panel))e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));
    }
}
internal static class Program {
    [STAThread] static void Main(){
        try{Native.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){Native.SetProcessDPIAware();}
        bool first; using(var mutex=new Mutex(true,@"Local\NeverScreen.App",out first)) {
            if(!first)return;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Tray());
        }
    }
}
}
