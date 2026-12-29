using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Windows.Globalization;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace NeverScreen {
internal static class Translator {
    internal sealed class Line {public string Text;public Rectangle Bounds;}
    static Translator(){System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;}
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(25)};
    internal static string ErrorText(Exception error){
        if(error is OperationCanceledException)return "Сервис перевода не ответил вовремя. Повторите попытку.";
        if(error is HttpRequestException)return "Не удалось связаться с MyMemory. Проверьте подключение и повторите.";
        return error.Message;
    }
    // Используем системные WinMD без установки Windows SDK.
    static async Task<T> AwaitResult<T>(IAsyncOperation<T> operation,CancellationToken cancel){
        using(cancel.Register(operation.Cancel)){
            try{
                while(operation.Status==AsyncStatus.Started)await Task.Delay(15).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();return operation.GetResults();
            }finally{operation.Close();}
        }
    }
    public static async Task<string> Recognize(Bitmap image,CancellationToken cancel){
        return string.Join(" ",(await Lines(image,cancel)).Select(line=>line.Text));
    }
    internal static async Task<List<Line>> Lines(Bitmap image,CancellationToken cancel){
        var direct=await LinesCore(image,cancel,"en");
        // Русский OCR помогает исключить кириллицу, ошибочно принятую английским OCR за латиницу.
        if(OcrEngine.AvailableRecognizerLanguages.Any(l=>l.LanguageTag.Split('-')[0]=="ru")){
            var russian=await LinesCore(image,cancel,"ru");
            direct=direct.Where(line=>!russian.Any(r=>
                r.Text.Count(c=>c>='А'&&c<='я')>=3 && r.Text.Count(c=>c>='А'&&c<='я')>r.Text.Count(c=>(c>='A'&&c<='Z')||(c>='a'&&c<='z')) &&
                Rectangle.Intersect(line.Bounds,r.Bounds).Width>=line.Bounds.Width*.45 &&
                Rectangle.Intersect(line.Bounds,r.Bounds).Height>=line.Bounds.Height*.45)).ToList();
        }
        if(direct.Sum(l=>l.Text.Count(char.IsLetter))>=12)return direct;
        // Если стандартное OCR не справилось, пробуем умеренный наклон в обе стороны.
        foreach(float angle in new[]{-12f,12f,-22f,22f}){
            cancel.ThrowIfCancellationRequested();
            using(var rotated=new Bitmap(image.Width,image.Height))
            using(var g=Graphics.FromImage(rotated)){
                var corners=new[]{image.GetPixel(0,0),image.GetPixel(image.Width-1,0),image.GetPixel(0,image.Height-1),image.GetPixel(image.Width-1,image.Height-1)};
                g.Clear(corners.OrderBy(c=>c.GetBrightness()).ElementAt(1));g.TranslateTransform(image.Width/2f,image.Height/2f);g.RotateTransform(angle);
                g.TranslateTransform(-image.Width/2f,-image.Height/2f);g.DrawImageUnscaled(image,0,0);
                var candidate=await LinesCore(rotated,cancel,"en");
                if(candidate.Sum(l=>l.Text.Count(char.IsLetter))<=direct.Sum(l=>l.Text.Count(char.IsLetter)))continue;
                using(var m=new Matrix()){
                    m.Translate(image.Width/2f,image.Height/2f);m.Rotate(-angle);m.Translate(-image.Width/2f,-image.Height/2f);
                    foreach(var line in candidate){
                        var r=line.Bounds;var pts=new[]{new PointF(r.Left,r.Top),new PointF(r.Right,r.Top),new PointF(r.Right,r.Bottom),new PointF(r.Left,r.Bottom)};
                        m.TransformPoints(pts);
                        line.Bounds=Rectangle.Intersect(new Rectangle(System.Drawing.Point.Empty,image.Size),Rectangle.FromLTRB((int)Math.Floor(pts.Min(p=>p.X)),(int)Math.Floor(pts.Min(p=>p.Y)),(int)Math.Ceiling(pts.Max(p=>p.X)),(int)Math.Ceiling(pts.Max(p=>p.Y))));
                    }
                }
                direct=candidate.Where(l=>l.Bounds.Width>0&&l.Bounds.Height>0).ToList();
                if(direct.Sum(l=>l.Text.Count(char.IsLetter))>=12)break;
            }
        }
        return direct;
    }
    static async Task<List<Line>> LinesCore(Bitmap image,CancellationToken cancel,string language){
        var engine=OcrEngine.AvailableRecognizerLanguages.Where(l=>l.LanguageTag.Split('-')[0]==language)
            .Select(l=>OcrEngine.TryCreateFromLanguage(l)).FirstOrDefault();
        if(engine==null)throw new InvalidOperationException("Добавьте компонент распознавания текста для английского языка в настройках языков Windows.");
        using(var stream=new InMemoryRandomAccessStream()){
            using(var bytes=new MemoryStream()){
                image.Save(bytes,ImageFormat.Bmp);
                using(var writer=new DataWriter(stream.GetOutputStreamAt(0))){
                    writer.WriteBytes(bytes.ToArray());await AwaitResult<uint>(writer.StoreAsync(),cancel);
                }
            }
            stream.Seek(0);
            var decoder=await AwaitResult(BitmapDecoder.CreateAsync(stream),cancel);
            var transform=new BitmapTransform();
            // Увеличиваем мелкие буквы только для OCR. Снимок и координаты правок остаются исходными.
            double scale=Math.Min(2,(double)OcrEngine.MaxImageDimension/Math.Max(image.Width,image.Height));
            transform.ScaledWidth=(uint)Math.Max(1,image.Width*scale);transform.ScaledHeight=(uint)Math.Max(1,image.Height*scale);
            using(var bitmap=await AwaitResult(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,transform,ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage),cancel)){
                var result=await AwaitResult(engine.RecognizeAsync(bitmap),cancel);
                var lines=new List<Line>();
                foreach(var line in result.Lines){
                    Rectangle box=Rectangle.Empty;
                    var segment=new StringBuilder();Rectangle previous=Rectangle.Empty;
                    foreach(var word in line.Words){
                        var r=word.BoundingRect;
                        var rect=Rectangle.FromLTRB((int)Math.Floor(r.X/scale),(int)Math.Floor(r.Y/scale),(int)Math.Ceiling((r.X+r.Width)/scale),(int)Math.Ceiling((r.Y+r.Height)/scale));
                        if(!previous.IsEmpty && rect.Left-previous.Right>Math.Max(24,Math.Max(rect.Height,previous.Height)*3)){
                            AddLine(lines,segment.ToString(),box,image.Size);box=Rectangle.Empty;segment.Clear();
                        }
                        if(segment.Length>0)segment.Append(' ');segment.Append(word.Text);
                        box=box.IsEmpty?rect:Rectangle.Union(box,rect);previous=rect;
                    }
                    AddLine(lines,segment.ToString(),box,image.Size);
                }
                return lines;
            }
        }
    }
    static void AddLine(List<Line> lines,string text,Rectangle box,System.Drawing.Size size){
        if(box.IsEmpty)return;
        box.Inflate(1,1);box.Intersect(new Rectangle(System.Drawing.Point.Empty,size));
        if(box.Width>0 && box.Height>0)lines.Add(new Line{Text=text,Bounds=box});
    }
    internal static void ReplaceLine(Graphics output,Bitmap source,Rectangle box,string translation){
        // Медиана цветов по границе устойчива к отдельным тёмным и светлым штрихам.
        var samples=new List<Color>();
        for(int x=box.Left;x<box.Right;x+=Math.Max(1,box.Width/100)){
            samples.Add(source.GetPixel(x,box.Top));samples.Add(source.GetPixel(x,box.Bottom-1));
        }
        var bg=samples.OrderBy(c=>c.GetBrightness()).ElementAt(samples.Count/2);
        using(var fill=new SolidBrush(bg))output.FillRectangle(fill,box);
        if(string.IsNullOrWhiteSpace(translation))return;
        using(var path=new GraphicsPath())using(var family=new FontFamily("Segoe UI"))
        using(var ink=new SolidBrush(bg.GetBrightness()>.53?Color.FromArgb(22,22,22):Color.WhiteSmoke)){
            path.AddString(translation,family,0,32,System.Drawing.Point.Empty,StringFormat.GenericTypographic);
            var bounds=path.GetBounds();if(bounds.Width<=0 || bounds.Height<=0)return;
            float factor=Math.Min(box.Width/bounds.Width,box.Height/bounds.Height);
            using(var m=new Matrix(factor,0,0,factor,box.Left-bounds.Left*factor,box.Top+(box.Height-bounds.Height*factor)/2-bounds.Top*factor)){
                path.Transform(m);output.SmoothingMode=SmoothingMode.AntiAlias;output.FillPath(ink,path);
            }
        }
    }
    internal static List<List<Line>> Paragraphs(IEnumerable<Line> lines){
        var groups=new List<List<Line>>();
        foreach(var line in lines){
            var r=line.Bounds;int h=r.Height;
            var group=groups.LastOrDefault(candidate=>{
                var previous=candidate[candidate.Count-1];
                return r.Top>=previous.Bounds.Top+h/2 &&
                r.Top-previous.Bounds.Bottom<=Math.Max(5,h) &&
                Math.Abs(previous.Bounds.Height-h)<=Math.Max(3,h/3) &&
                Math.Abs(r.Left-candidate[0].Bounds.Left)<=Math.Max(8,h*2) &&
                previous.Text.Contains(" ") && line.Text.Contains(" ");
            });
            if(group==null){group=new List<Line>();groups.Add(group);}
            group.Add(line);
        }
        return groups;
    }
    // Раскладываем перевод по исходным строкам; промежутки между ними остаются прозрачными.
    internal static void DrawParagraph(Graphics g,Bitmap source,List<Line> lines,string text){
        var words=text.Split(new[]{' ','\r','\n','\t'},StringSplitOptions.RemoveEmptyEntries);
        int pos=0,remainingWidth=lines.Sum(l=>l.Bounds.Width);
        for(int i=0;i<lines.Count;i++){
            int begin=pos;
            if(i==lines.Count-1)pos=words.Length;
            else if(pos<words.Length){
                int remaining=0;for(int j=pos;j<words.Length;j++)remaining+=words[j].Length+1;
                double target=(double)remaining*lines[i].Bounds.Width/remainingWidth;
                int used=words[pos++].Length+1;
                while(pos<words.Length-(lines.Count-i-1) && used+(words[pos].Length+1)*.5<target)used+=words[pos++].Length+1;
            }
            ReplaceLine(g,source,lines[i].Bounds,string.Join(" ",words,begin,pos-begin));
            remainingWidth-=lines[i].Bounds.Width;
        }
    }
    static IEnumerable<string> Parts(string text){
        // Лимит сервиса на сегмент задан в байтах UTF-8.
        while(Encoding.UTF8.GetByteCount(text)>480){
            int cut=Math.Min(480,text.Length);
            while(Encoding.UTF8.GetByteCount(text.Substring(0,cut))>480 || char.IsHighSurrogate(text[cut-1]))cut--;
            int sentence=text.LastIndexOfAny(new[]{'.','!','?'},cut-1);
            if(sentence>=0 && sentence+1<text.Length && char.IsWhiteSpace(text[sentence+1]))cut=sentence+1;
            else {int space=text.LastIndexOf(' ',cut-1);if(space>0)cut=space;}
            yield return text.Substring(0,cut);text=text.Substring(cut).TrimStart();
        }
        if(text.Length>0)yield return text;
    }
    static readonly Dictionary<string,string> cache=new Dictionary<string,string>();
    public static async Task<string> Translate(string text,CancellationToken cancel){
        lock(cache){string found;if(cache.TryGetValue(text,out found))return found;}
        var parts=new List<string>();
        foreach(var part in Parts(text)){
            string url="https://api.mymemory.translated.net/get?langpair=en%7Cru&q="+Uri.EscapeDataString(part);
            using(var response=await http.GetAsync(url,cancel)){
                if((int)response.StatusCode==429)throw new InvalidOperationException("MyMemory исчерпал лимит запросов. Повторите позже.");
                response.EnsureSuccessStatusCode();
                var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
                if(Convert.ToString(data["responseStatus"])!="200")throw new InvalidOperationException("Сервис перевода временно недоступен или исчерпан лимит запросов.");
                var result=(Dictionary<string,object>)data["responseData"];
                string translation=System.Net.WebUtility.HtmlDecode(Convert.ToString(result["translatedText"]));
                if(string.IsNullOrWhiteSpace(translation))throw new InvalidOperationException("Сервис вернул пустой перевод.");
                parts.Add(translation);
            }
        }
        var value=string.Join(" ",parts);
        lock(cache){if(cache.Count>=256)cache.Clear();cache[text]=value;}
        return value;
    }
}
internal sealed class TranslationCard : Panel {
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    readonly TextBox body=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill};
    readonly Button copy=Theme.Button("Копировать перевод",true);
    public TranslationCard(){
        Size=new System.Drawing.Size(354,172);Padding=new Padding(8);BackColor=Theme.Panel;Cursor=Cursors.Default;
        var top=new Panel{Dock=DockStyle.Top,Height=27};
        top.Controls.Add(new Label{Text="Перевод   EN → RU",AutoSize=true,ForeColor=Color.Wheat});
        var close=new Button{Text="×",Dock=DockStyle.Right,Width=28,AccessibleName="Закрыть перевод"};close.Click+=delegate{Dispose();};top.Controls.Add(close);
        copy.Dock=DockStyle.Bottom;copy.Enabled=false;copy.Click+=delegate{try{Clipboard.SetText(body.Text);copy.Text="Скопировано";}catch(System.Runtime.InteropServices.ExternalException){copy.Text="Повторить копирование";}};
        Controls.Add(body);Controls.Add(copy);Controls.Add(top);
    }
    public async void Run(Bitmap image){
        var token=stop.Token;
        try{
            body.Text="Распознавание на компьютере…";
            string source;
            using(image)source=await Task.Run(()=>Translator.Recognize(image,token),token);
            token.ThrowIfCancellationRequested();
            if(source.Length==0){body.Text="Английский текст не найден. Попробуйте выделить другую область.";return;}
            body.Text="Перевод через MyMemory…";
            string result=await Translator.Translate(source,token);
            token.ThrowIfCancellationRequested();body.Text=result;copy.Enabled=true;
        }catch(OperationCanceledException){if(!token.IsCancellationRequested)body.Text="Сервис не ответил вовремя. Повторите перевод.";}
        catch(Exception ex){if(!token.IsCancellationRequested)body.Text=ex is HttpRequestException?"Нет связи с сервисом перевода. Проверьте подключение и повторите.":ex.Message;}
    }
    protected override void Dispose(bool disposing){if(disposing&&!IsDisposed){stop.Cancel();stop.Dispose();}base.Dispose(disposing);}
}
}
