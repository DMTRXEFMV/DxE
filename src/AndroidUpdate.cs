using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// Only used by the installed version, with the APK extracted from the verified package.
internal static class AndroidUpdate {
    internal const int VersionCode=15;
    internal static readonly string Target="/sdcard/Download/DxE-2.15.0.apk";
    internal static volatile string Status="Ожидание телефона";
    internal static volatile bool Notify;
    internal static volatile bool Requested;
    internal static int InstalledCode(string dump){
        var m=Regex.Match(dump??"",@"(?m)^\s*versionCode=(\d+)(?:\s|$)");
        int v;
        return m.Success&&int.TryParse(m.Groups[1].Value,out v)&&v>0?v:-1;
    }
    static void Notice(string text){Status=text;Notify=true;}
    internal static bool Ensure(string folder,string serial,bool installed,bool requested,
                                string state,Func<string,int,string> device){
        try{
            int old=installed?InstalledCode(device("shell dumpsys package app.tactdeck.panel",12000)):0;
            if(old<0){Status="Версию Android определить не удалось";return installed;}
            if(old>=VersionCode){Status=old==VersionCode?"Android · 2.15.0":"APK · сборка "+old;return true;}
            string hash=Download.Hash(Encoding.UTF8.GetBytes(serial)).Substring(0,24);
            string marker=Path.Combine(state,"apk-"+hash+"-"+VersionCode+".txt");
            if(!requested&&File.Exists(marker)){
                Status=File.ReadAllText(marker);
                return installed;
            }
            if(!installed&&!requested){Status="Установите APK через меню TaktDex";return false;}
            string apk=Path.Combine(folder,"DxE.apk");
            if(!File.Exists(apk)){Notice("Нет проверенного APK. Повторите установку TaktDex.");return installed;}
            Status="Установка APK. Проверьте экран телефона";
            string result=device("install -r \""+apk+"\"",90000);
            if(Regex.IsMatch(result??"",@"(?m)^Success\s*$")){
                if(File.Exists(marker))File.Delete(marker);
                Notice("На телефон установлена версия 2.15.0");
                return true;
            }
            if((result??"").Contains("UPDATE_INCOMPATIBLE")){
                Notice("Подпись APK отличается. Старая версия сохранена.");
            }else if((result??"").Contains("VERSION_DOWNGRADE")){
                Status="На телефоне более новая версия";return true;
            }else{
                string copied=device("push \""+apk+"\" "+Target,25000);
                if(copied==null){Notice("APK не передан. Проверьте USB и повторите через меню.");return installed;}
                Notice("Откройте «Загрузки» → DxE-2.15.0.apk на телефоне");
            }
            Directory.CreateDirectory(state);
            File.WriteAllText(marker,Status);
            return installed;
        }catch{Notice("Не удалось обновить APK. Повторите через меню.");return installed;}
    }
}
