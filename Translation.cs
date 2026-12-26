using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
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
    static Translator(){System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;}
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(25)};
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
        var engine=OcrEngine.AvailableRecognizerLanguages.Where(l=>l.LanguageTag.Split('-')[0]=="en")
            .Select(l=>OcrEngine.TryCreateFromLanguage(l)).FirstOrDefault();
        if(engine==null)throw new InvalidOperationException("Добавьте компонент распознавания текста для английского языка в настройках языков Windows.");
        using(var stream=new InMemoryRandomAccessStream()){
            using(var bytes=new MemoryStream()){
                image.Save(bytes,ImageFormat.Png);
                using(var writer=new DataWriter(stream.GetOutputStreamAt(0))){
                    writer.WriteBytes(bytes.ToArray());await AwaitResult<uint>(writer.StoreAsync(),cancel);
                }
            }
            stream.Seek(0);
            var decoder=await AwaitResult(BitmapDecoder.CreateAsync(stream),cancel);
            var transform=new BitmapTransform();
            double scale=Math.Min(1,(double)OcrEngine.MaxImageDimension/Math.Max(image.Width,image.Height));
            transform.ScaledWidth=(uint)Math.Max(1,image.Width*scale);transform.ScaledHeight=(uint)Math.Max(1,image.Height*scale);
            using(var bitmap=await AwaitResult(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,transform,ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage),cancel)){
                var result=await AwaitResult(engine.RecognizeAsync(bitmap),cancel);
                return string.Join(" ",result.Lines.Select(line=>line.Text)).Trim();
            }
        }
    }
    static IEnumerable<string> Parts(string text){
        // Лимит сервиса на сегмент задан в байтах UTF-8.
        while(Encoding.UTF8.GetByteCount(text)>480){
            int cut=Math.Min(480,text.Length);
            while(Encoding.UTF8.GetByteCount(text.Substring(0,cut))>480 || char.IsHighSurrogate(text[cut-1]))cut--;
            int space=text.LastIndexOf(' ',cut-1);if(space>0)cut=space;
            yield return text.Substring(0,cut);text=text.Substring(cut).TrimStart();
        }
        if(text.Length>0)yield return text;
    }
    public static async Task<string> Translate(string text,CancellationToken cancel){
        var parts=new List<string>();
        foreach(var part in Parts(text)){
            string url="https://api.mymemory.translated.net/get?langpair=en%7Cru&q="+Uri.EscapeDataString(part);
            using(var response=await http.GetAsync(url,cancel)){
                response.EnsureSuccessStatusCode();
                var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await response.Content.ReadAsStringAsync());
                if(Convert.ToString(data["responseStatus"])!="200")throw new InvalidOperationException("Сервис перевода временно недоступен или исчерпан лимит запросов.");
                var result=(Dictionary<string,object>)data["responseData"];
                string translation=System.Net.WebUtility.HtmlDecode(Convert.ToString(result["translatedText"]));
                if(string.IsNullOrWhiteSpace(translation))throw new InvalidOperationException("Сервис вернул пустой перевод.");
                parts.Add(translation);
            }
        }
        return string.Join(" ",parts);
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
