using System;
using System.IO;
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

    private static volatile string status="Ожидание проверки";
    private static int checking;
    private static long due;
    internal static volatile bool Restart;
    internal static volatile bool Deferred=false;
    internal static string Status {get{return status;}}
    internal static void Check(string cache,int current,bool manual){
        if(Restart||(!manual&&DateTime.UtcNow.Ticks<Interlocked.Read(ref due))||Interlocked.Exchange(ref checking,1)!=0)return;
        status="Проверка GitHub Releases…";
        Interlocked.Exchange(ref due,DateTime.UtcNow.AddMinutes(30).Ticks);
        ThreadPool.QueueUserWorkItem(delegate{
            try{
                var bytes=Download.Fetch(false);
                int candidate=Release.Verify(bytes,Magic);
                int next=Stage(bytes,cache,current);
                Interlocked.Exchange(ref due,DateTime.UtcNow.AddHours(6).Ticks);
                if(next>current){
                    status="Готова версия "+Version(next);
                    Restart=true;
                }else if(candidate>current)status="Сборка пропущена после неудачного запуска";
                else status=DateTime.Now.ToString("HH:mm")+" · Установлена актуальная версия";
            }catch(CryptographicException){status="Неверная подпись. Обновление отклонено";}
            catch(InvalidDataException){status="Некорректный пакет. Повтор через 30 минут";}
            catch(UnauthorizedAccessException){status="Нет доступа к папке обновлений";}
            catch{status="Обновление недоступно. Повтор через 30 минут";}
            finally{Interlocked.Exchange(ref checking,0);}
        });
    }
}
