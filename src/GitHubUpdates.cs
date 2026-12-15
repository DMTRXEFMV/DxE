using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Security.Cryptography;

internal static class GitHubUpdates {
    internal const string Magic=Release.PublicMagic;
    internal static string Version(int n){
        return String.Format("{0}.{1}.{2}",n/10000,(n/100)%100,n%100);
    }
    internal static int Stage(byte[] bytes,string cache,int current){
        int next=Release.Verify(bytes,Magic);
        Release.Unpack(bytes,null,Magic);
        if(next<=current)return current;
        string dest=Path.Combine(cache,Release.Name(next));
        if(File.Exists(dest+".failed"))return current;
        Directory.CreateDirectory(cache);
        if(Release.Cached(cache,Magic)>=next)return current;
        string temp=dest+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                stream.Write(bytes,0,bytes.Length);stream.Flush(true);
            }
            if(Release.Verify(Release.Read(temp),Magic)!=next)throw new InvalidDataException();
            if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
        }finally{if(File.Exists(temp))File.Delete(temp);}
        return next;
    }

    static readonly object logLock=new object();
    internal static readonly string LogPath=Path.Combine(Release.Root,"updates.log");
    internal static void Record(string line){
        try{
            lock(logLock){
                Directory.CreateDirectory(Release.Root);
                var file=new FileInfo(LogPath);
                if(file.Exists&&file.Length>=65536){
                    if(File.Exists(LogPath+".old"))File.Replace(LogPath,LogPath+".old",null);
                    else File.Move(LogPath,LogPath+".old");
                }
                File.AppendAllText(LogPath,DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")+"  "+line+Environment.NewLine);
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
    }
    static readonly UpdateCycle cycle=new UpdateCycle(()=>DateTime.UtcNow,Record);
    internal static bool Restart {get{return cycle.Ready;}}
    internal static volatile bool Deferred;
    static volatile string waiting="";
    internal static string Status {get{return cycle.Status+(Restart&&waiting.Length>0?" · "+waiting:"");}}
    internal static void Check(string cache,int current,bool manual){
        if(!cycle.Begin(manual))return;
        ThreadPool.QueueUserWorkItem(delegate{
            cycle.Run(cache,current,()=>Download.Fetch(false,Record));
        });
    }
    internal static string Block(bool deferred,bool paused,bool game,bool editor,bool usbBusy,DateTime now,DateTime after){
        if(deferred)return "Отложено до следующего запуска";
        if(paused)return "Ожидаем пробуждения панели";
        if(game)return "Ожидаем выхода из игры";
        if(editor)return "Закройте настройки для перезапуска";
        if(now<after)return "Перезапуск после "+after.ToLocalTime().ToString("HH:mm:ss");
        if(usbBusy)return "Завершаем обмен по USB";
        return "";
    }
    internal static void Pending(string reason){
        if(waiting==reason)return;
        waiting=reason;
        if(reason.Length>0)Record("Waiting: "+reason);
    }
}

// One worker at a time. The existing Windows timer polls this scheduler, so retries
// never block the UI or leave sleeping worker threads behind.
internal sealed class UpdateCycle {
    static readonly int[] Backoff={10,45,180,900,1800};
    readonly Func<DateTime> clock;
    readonly Action<string> trace;
    readonly object gate=new object();
    internal volatile string Status="Ожидание проверки";
    internal volatile bool Ready;
    bool running;
    DateTime due;
    int failures,attempt;
    internal UpdateCycle(Func<DateTime> clock,Action<string> trace){this.clock=clock;this.trace=trace;}
    internal bool Begin(bool manual){
        lock(gate){
            if(Ready||running||!manual&&clock()<due)return false;
            running=true;
            Status="Проверка GitHub Releases…";
            return true;
        }
    }
    internal void Run(string cache,int current,Func<byte[]> fetch){
        bool downloading=true;
        try{
            trace("Check "+GitHubUpdates.Version(current)+" attempt "+(++attempt));
            byte[] data=fetch();
            downloading=false;
            trace("Verifying package");
            int candidate=Release.Verify(data,Release.PublicMagic);
            int next=GitHubUpdates.Stage(data,cache,current);
            failures=attempt=0;
            due=clock().AddHours(6);
            bool upgrade=next>current;
            Status=upgrade?"Готова версия "+GitHubUpdates.Version(next):
                candidate>current?"Сборка пропущена после неудачного запуска":
                candidate<current?"На ПК установлена более новая версия":
                clock().ToLocalTime().ToString("HH:mm")+" · Установлена актуальная версия";
            trace("Verified "+candidate+"; "+(upgrade?"staged":candidate>current?"quarantined":"no upgrade"));
            Ready=upgrade;
        }catch(WebException e){
            var response=e.Response as HttpWebResponse;
            if(response!=null){
                using(response){
                    int code=(int)response.StatusCode;
                    Retry("GitHub · HTTP "+code,RetryableHttp(code),response.Headers["Retry-After"]);
                }
            }else{
                bool tls=e.Status==WebExceptionStatus.TrustFailure||e.Status==WebExceptionStatus.SecureChannelFailure;
                string message=tls?"Ошибка защищённого соединения":e.Status==WebExceptionStatus.Timeout?
                    "Истекло время загрузки":e.Status==WebExceptionStatus.NameResolutionFailure?
                    "Не найден сервер GitHub":"Нет связи с GitHub";
                trace("Network "+e.Status);
                Retry(message,!tls,null);
            }
        }catch(TimeoutException){Retry("Истекло время загрузки",true,null);}
        catch(CryptographicException){Retry("Подпись отклонена",false,null);}
        catch(InvalidDataException){Retry("Недопустимый адрес или пакет",false,null);}
        catch(UnauthorizedAccessException){Retry("Нет доступа к папке обновлений",false,null);}
        catch(IOException e){
            trace("I/O "+e.GetType().Name);
            Retry(downloading?"Загрузка прервалась":"Ошибка записи обновления",downloading,null);
        }catch(Exception e){
            trace("Check failed: "+e.GetType().Name);
            Retry("Не удалось проверить обновление",false,null);
        }finally{
            lock(gate){running=false;}
        }
    }
    internal static bool RetryableHttp(int code){
        return code==408||code==404||code==500||code==502||code==503||code==504;
    }
    internal static int ServerDelay(string header,DateTime now){
        int seconds;DateTimeOffset date;
        if(Int32.TryParse(header,out seconds))return Math.Min(Math.Max(seconds,0),86400);
        if(DateTimeOffset.TryParse(header,System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal,out date))
            return (int)Math.Min(86400,Math.Max(0,Math.Ceiling((date.UtcDateTime-now).TotalSeconds)));
        return 0;
    }
    void Retry(string reason,bool transient,string retryAfter){
        var now=clock();
        int delay=transient?Backoff[failures]:1800;
        failures=transient?Math.Min(failures+1,Backoff.Length-1):0;
        delay=Math.Max(delay,ServerDelay(retryAfter,now));
        due=now.AddSeconds(delay);
        Status=reason+" · Повтор в "+due.ToLocalTime().ToString("HH:mm:ss");
        trace(reason+"; retry in "+delay+"s");
    }
}
