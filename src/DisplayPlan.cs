using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Security.Cryptography;
using System.Collections.Generic;

public sealed class DisplayScene {
    // 0 Windows, 1..4 built-in films, 5 Horizon, 6 local file, 7 folder, 8 black, 9 panel.
    public int Kind {get;set;}
    public string File {get;set;}
    public string Folder {get;set;}
    public int Fit {get;set;}
    public int Crop {get;set;}
    public int Dim {get;set;}
    public int Night {get;set;}
    public int Effect {get;set;}
    public bool Shuffle {get;set;}
    public int Interval {get;set;}
    public DisplayScene(){Crop=50;Night=0;Interval=10;}
    internal static readonly string[] Names={"Фотографии Windows","Ночной дождь","Над Землёй","Перевал","Расплав","Горизонт · чёрная дыра","Своё фото или видео","Папка фотографий","Тёмный фон","Как на телефоне"};
    internal static readonly string[] Pictures={".jpg",".jpeg",".png",".bmp",".jfif",".tif",".tiff",".gif"};
    internal static bool IsImage(string file){return Pictures.Contains(Path.GetExtension(file).ToLowerInvariant());}
    internal static bool IsVideo(string file){return new[]{".mp4",".m4v",".mov",".wmv",".webm"}.Contains(Path.GetExtension(file).ToLowerInvariant());}
    internal static bool Accept(string f,bool directory){
        if(!Looks.LocalPath(f)||f.Length>1024||f.Any(Char.IsControl))return false;
        try{
            var drive=new DriveInfo(Path.GetPathRoot(f));
            return (drive.DriveType==DriveType.Fixed||drive.DriveType==DriveType.Removable)&&(directory||IsImage(f)||IsVideo(f));
        }catch{return false;}
    }
    internal void Validate(){
        if(Kind<0||Kind>=Names.Length||Fit<0||Fit>2||Crop<0||Crop>100||Dim<0||Dim>100||Night<0||Night>100||
           Effect<0||Effect>4||Interval<3||Interval>3600||Kind==6&&!Accept(File,false)||Kind==7&&!Accept(Folder,true))
            throw new FormatException("Проверьте фон монитора и выберите локальный файл или папку.");
    }
    internal bool Same(DisplayScene b){
        return Kind==b.Kind&&(Kind!=6||File==b.File)&&(Kind!=7||Folder==b.Folder&&Shuffle==b.Shuffle&&Interval==b.Interval);
    }
}
public sealed class DisplayPlan {
    public DisplayScene[] Items {get;set;}
    public int Mode {get;set;}
    public int Idle {get;set;}
    public int Gap {get;set;}
    public int Clock {get;set;}
    public int Position {get;set;}
    public int ClockSize {get;set;}
    public int Font {get;set;}
    public int Tint {get;set;}
    public int Rate {get;set;}
    public bool Drift {get;set;}
    public bool ByTime {get;set;}
    public string Second {get;set;}
    public Dictionary<string,int> Preferences {get;set;}
    public DisplayPlan(){
        Items=new[]{new DisplayScene(),new DisplayScene()};ClockSize=1;Position=2;
        Preferences=new Dictionary<string,int>();
    }
    internal static readonly string[] Modes={"Дублировать","Расширить","Разные заставки","Только основной","Только второй"};
    internal static readonly string[] Fonts={"Segoe UI","Bahnschrift","Consolas","Georgia"};
    internal void Validate(){
        if(Items==null||Items.Length!=2||Items.Any(x=>x==null)||Mode<0||Mode>4||Idle<0||Idle>2||Gap<0||Gap>300||
           Clock<0||Clock>3||Position<0||Position>2||ClockSize<0||ClockSize>2||Tint<0||Tint>3||Font<0||Font>=Fonts.Length||
           Rate<0||Rate>2||(Second??"").Length>2048)throw new FormatException("Проверьте размещение заставки.");
        foreach(var x in Items)x.Validate();
        if(Preferences==null||Preferences.Count>64||Preferences.Any(x=>x.Key.Length>128||x.Value<0||x.Value>4))Preferences=new Dictionary<string,int>();
    }
    internal int Index(int display){return Mode==2?Math.Min(display,1):Mode==4?1:0;}
    internal bool Active(int i,int screens){return screens==1||Mode<3||Mode==3&&i==0||Mode==4&&i==1;}
    internal bool HasClock(int i,int screens){return Active(i,screens)?(Clock&(1<<Math.Min(i,1)))!=0:Idle==1;}
    internal static string PreferenceKey(DisplayScene x,string monitors){
        return Download.Hash(System.Text.Encoding.UTF8.GetBytes(monitors+"|"+x.Kind+"|"+(x.Kind==6?x.File:x.Kind==7?x.Folder:"")));
    }
}

// These are optional high resolution assets, separate from the signed app and its size limits.
internal static class HorizonFilm {
    internal static readonly string[] Files={"Horizon-4K-3840x2160-60.mp4","Horizon-Panorama-3840x1080-60.mp4"};
    internal static readonly string[] Digest={"971BD95FF6CA72094FB31B3DB620383E95D147C430B12176495F6B7657834C13","4DA9011B34FE438602DE1CC1A2FAF103A0461BD643DFCA4DC502FD9B61CD4772"};
    static readonly long[] Sizes={145014797,49430842};
    static readonly object[] gates={new object(),new object()};
    static readonly DateTime[] verified=new DateTime[2],retry=new DateTime[2];
    static readonly string[] status={"",""};
    internal static string State(bool span){return status[span?1:0];}
    internal static bool Valid(string name,int i){
        var file=new FileInfo(name);
        if(!file.Exists||file.Length!=Sizes[i])return false;
        using(var input=file.OpenRead())using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(input)).Replace("-","")==Digest[i];
    }
    internal static void Prepare(bool span){ThreadPool.QueueUserWorkItem(x=>Get(span));}
    internal static string Get(bool span){
        int i=span?1:0;
        lock(gates[i]){
            string dir=Path.Combine(Release.Root,"Scenes"),file=Path.Combine(dir,Files[i]);
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".part";
            try{
                Directory.CreateDirectory(dir);
                var info=new FileInfo(file);
                if(info.Exists&&info.Length==Sizes[i]&&(verified[i]==info.LastWriteTimeUtc||Valid(file,i))){
                    verified[i]=info.LastWriteTimeUtc;status[i]="Горизонт · готово";return file;
                }
                if(DateTime.UtcNow<retry[i])return null;
                status[i]="Загружаем «Горизонт»…";
                ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
                Uri url=new Uri("https://github.com/DMTRXEFMV/TaktDex/releases/download/v2.16.0/"+Files[i]);
                for(int attempt=0;attempt<6;attempt++){
                    if(!Download.Allowed(url,false))throw new InvalidDataException();
                    var req=(HttpWebRequest)WebRequest.Create(url);
                    req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=30000;req.UserAgent="TaktDex/2.16";
                    using(var res=(HttpWebResponse)req.GetResponse()){
                        if((int)res.StatusCode>=300&&(int)res.StatusCode<400){url=new Uri(url,res.Headers["Location"]);continue;}
                        if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>Sizes[i])throw new InvalidDataException();
                        using(var src=res.GetResponseStream())using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            byte[] buf=new byte[65536];int n;
                            while((n=src.Read(buf,0,buf.Length))>0){
                                if(dst.Length+n>Sizes[i])throw new InvalidDataException();
                                dst.Write(buf,0,n);status[i]="Горизонт · "+dst.Length*100/Sizes[i]+"%";
                            }
                        }
                    }
                    if(!Valid(tmp,i))throw new InvalidDataException();
                    if(File.Exists(file))File.Replace(tmp,file,null);
                    else File.Move(tmp,file);
                    verified[i]=File.GetLastWriteTimeUtc(file);status[i]="Горизонт · готово";return file;
                }
                throw new InvalidDataException();
            }catch{retry[i]=DateTime.UtcNow.AddSeconds(15);status[i]="Горизонт · проверьте соединение";return null;}
            finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
        }
    }
}
