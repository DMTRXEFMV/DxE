using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Text;
using System.Security.Cryptography;

class Starter {
    const string title="TaktDex";
    static string root=Release.Root, cache=Release.Cache, feed;
    static string StatusFile=Path.Combine(root,"update.txt");
    static void Report(string s){
        try{File.WriteAllText(StatusFile,DateTime.Now.ToString("HH:mm")+"  ·  "+s,Encoding.UTF8);}catch{}
    }
    static int Check(int v){
        try{
            if(!Directory.Exists(feed)){Report("Диск недоступен. Работаем локально");return v;}
            int next=Release.Pull(feed,cache,v);
            Report(next>v?"Получена проверенная сборка "+next:"Новых сборок нет");return next;
        }catch(CryptographicException){Report("Неверная подпись. Обновление отклонено");}
        catch{Report("Пакет недоступен или неполон. Повтор через 5 мин");}
        return v;
    }
    static void Edit(){
        try{using(var e=EventWaitHandle.OpenExisting(@"Local\DXE.Edit.v2"))e.Set();}catch{}
    }
    static void Start(string[] args){
        Directory.CreateDirectory(root);
        var source=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
        string config=Path.Combine(root,"channel.txt");
        if(!String.Equals(source,root,StringComparison.OrdinalIgnoreCase)){
            feed=source;File.WriteAllText(config,feed);
            var app=Path.Combine(root,"DxE.exe");
            try{File.Copy(Application.ExecutablePath,app,true);}catch(IOException){}
        }else feed=File.Exists(config)?File.ReadAllText(config):"";
        var v=Release.Cached(cache);
        if(v==0)v=Check(0);
        if(v==0)throw new Exception("Нет проверенной сборки. Дождитесь синхронизации папки с подписанными пакетами и запустите DxE.exe из неё.");
        using(var ready=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DXE.Ready.v2"))
        using(var upgrade=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DXE.Upgrade.v2"))
        using(var check=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DXE.Check.v2")){
            while(v>0){
                string dir=Release.Prepare(cache,v,root);
                var p=new ProcessStartInfo(Path.Combine(dir,"DeckApp.exe"),"--managed "+v+(args.Contains("--work")?" --work":"")){
                    UseShellExecute=false,WorkingDirectory=dir};
                ready.Reset();upgrade.Reset();
                using(var child=Process.Start(p)){
                    bool healthy=false;
                    for(int i=0;i<100&&!child.HasExited;i++){if(ready.WaitOne(250)){healthy=true;break;}}
                    if(!healthy){
                        if(!child.HasExited){Report("Ожидание запуска программы");child.WaitForExit();return;}
                        File.WriteAllText(Path.Combine(cache,Release.Name(v)+".failed"),"Startup error");
                        v=Release.Cached(cache);Report("Неудачный запуск. Восстановление предыдущей версии");
                        if(v==0)throw new Exception("Не удалось запустить сборку. Нет исправной резервной копии.");
                        continue;
                    }
                    int next=v;
                    DateTime due=DateTime.UtcNow;
                    while(!child.WaitForExit(600)){
                        if(next==v&&(check.WaitOne(0)||DateTime.UtcNow>=due)){
                            next=Check(v);due=DateTime.UtcNow.AddMinutes(5);
                            if(next!=v&&!child.HasExited)upgrade.Set();
                        }
                    }
                    if(next==v||child.ExitCode!=42)return;
                    v=next;
                }
            }
        }
    }
    [STAThread]static void Main(string[] args){
        bool first;
        using(var m=new Mutex(true,@"Local\DXE.Supervisor.v2",out first)){
            if(!first){Edit();return;}
            try{Start(args);}catch(Exception e){MessageBox.Show(e.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
}
