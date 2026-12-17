using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using Microsoft.Win32;

public sealed class PanelBindings {
    public string[] Quick {get;set;}
    public string[] Hand {get;set;}
    public string[] OnlyIn {get;set;}
    public string Favorite {get;set;}
    public bool InGames {get;set;}
    public bool FastV {get;set;}
    public PanelBindings(){
        Quick=new[]{"capture","players"};Hand=new[]{"capture","mute","waiting","recent"};
        OnlyIn=new[]{"","","",""};
    }
    internal static readonly string[] Ids={"off","capture","delay","players","play","mute","waiting","recent","favorite","deck","ai","tracker","calc","downloads","calendar"};
    internal static readonly string[] Titles={"Отключено","Скрин","Скрин · 3 с","Плеер","Пуск / пауза","Звук","Ждут меня","Окна","Мой чат","Пульт","Codex","Задачи","Калькулятор","Загрузки","Календарь"};
    internal static bool ValidId(string id){return Ids.Contains(id)||Regex.IsMatch(id??"",@"\Atile[0-8]\z");}
    internal static string Title(string id,Tile[] tiles){
        int i=Array.IndexOf(Ids,id);
        return i>=0?Titles[i]:tiles[id[4]-'0'].Name;
    }
    internal void Validate(){
        if(Quick==null||Quick.Length!=2||Hand==null||Hand.Length!=4||OnlyIn==null||OnlyIn.Length!=4||
           Quick.Concat(Hand).Any(a=>!ValidId(a))||OnlyIn.Any(x=>x==null||x.Length>100||x.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0))
            throw new FormatException("Проверьте кнопки, жесты и имена процессов без путей.");
    }
    internal object Public(Tile[] tiles){
        return new{quick=Quick,hand=Hand,labels=Quick.Concat(Hand).Select(k=>Title(k,tiles)).ToArray(),games=InGames,fast=FastV&&Hand[0]=="capture"};
    }
}
internal static class PanelActions {
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out uint id);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flag,UIntPtr info);
    [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int len);
    [StructLayout(LayoutKind.Sequential)]struct Rect {internal int x,y,r,b;}
    static readonly object gate=new object();
    static long lastShot,lastHand;
    static IntPtr shot;

    internal static int Hotkey(){
        try{
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\SkillBrains\Lightshot")){
                if(key==null||(int)key.GetValue("Hotkey_main_enabled",0)!=1)return 0;
                int vk=(int)key.GetValue("Hotkey_main_vk",0),mod=(int)key.GetValue("Hotkey_main_mod",0);
                if(mod<0||mod>7||!(vk>=112&&vk<=123||vk==44||mod!=0&&vk>=65&&vk<=90))return 0;
                return vk+(mod<<8);
            }
        }catch{return 0;}
    }
    internal static string KeyName(int key){
        return key==0?"Не настроено":((key&512)!=0?"Ctrl+":"")+((key&256)!=0?"Alt+":"")+((key&1024)!=0?"Shift+":"")+
            ((key&255)==44?"PrtSc":((System.Windows.Forms.Keys)(key&255)).ToString());
    }
    static bool Running(){
        var procs=Process.GetProcessesByName("Lightshot");bool active=false;
        foreach(var p in procs)using(p)try{if(!p.HasExited)active=true;}catch{}
        return active;
    }
    internal static string Status(int expected){
        int now=Hotkey();
        return !Running()?"Запустите Lightshot":now==0?"Проверьте клавишу области в Lightshot":expected!=0&&expected!=now?"Изменено на "+KeyName(now)+" · подтвердите в D×E":"Lightshot · "+KeyName(now);
    }
    static string App(IntPtr h){
        try{uint id;GetWindowThreadProcessId(h,out id);using(var p=Process.GetProcessById((int)id))return p.ProcessName;}catch{return "";}
    }
    static bool ShotWindow(IntPtr h){
        if(!"Lightshot".Equals(App(h),StringComparison.OrdinalIgnoreCase))return false;
        Rect r;var cls=new StringBuilder(128);GetClassName(h,cls,128);
        // Lightshot 5.5 uses a fullscreen dialog. A save/settings dialog must never match.
        if(cls.ToString()!="#32770"||!GetWindowRect(h,out r))return false;
        var screen=System.Windows.Forms.Screen.FromHandle(h).Bounds;
        return r.x<=screen.Left+2&&r.y<=screen.Top+2&&r.r>=screen.Right-2&&r.b>=screen.Bottom-2;
    }
    static bool Overlay(){
        var h=GetForegroundWindow();
        if(!ShotWindow(h)){shot=IntPtr.Zero;return false;}
        if(shot==IntPtr.Zero&&lastShot!=0&&Now-lastShot<4000)shot=h;
        return shot==h;
    }
    static long Now {get{return Stopwatch.GetTimestamp()*1000L/Stopwatch.Frequency;}}
    static bool Keys(int key){
        if(new[]{16,17,18,91,92,key&255}.Any(k=>(GetAsyncKeyState(k)&0x8000)!=0))return false;
        var seq=new List<byte>();
        if((key&512)!=0)seq.Add(17);
        if((key&256)!=0)seq.Add(18);
        if((key&1024)!=0)seq.Add(16);
        seq.Add((byte)(key&255));
        foreach(byte k in seq)keybd_event(k,0,0,UIntPtr.Zero);
        seq.Reverse();foreach(byte k in seq)keybd_event(k,0,2,UIntPtr.Zero);
        return true;
    }
    internal static string Capture(int expected){
        lock(gate){
            int hot=Hotkey();
            if(hot==0||!Running())return "absent";
            if(hot!=expected)return "changed";
            if(Now-lastShot<1600||ShotWindow(GetForegroundWindow())||!Keys(hot))return "busy";
            lastShot=Now;shot=IntPtr.Zero;return "shot";
        }
    }
    // Opaque, short-lived tickets. Consume before dispatch and never replay on reconnect.
    sealed class Ticket {internal long At;internal IntPtr Window;internal string Rev;internal uint Pid;}
    static readonly Dictionary<string,Ticket> tickets=new Dictionary<string,Ticket>();
    internal static void Clear(){lock(gate){tickets.Clear();}}
    internal static object State(DeckConfig cfg,string revision){
        lock(gate){
            long now=Now;var h=GetForegroundWindow();uint pid;GetWindowThreadProcessId(h,out pid);
            foreach(string k in tickets.Where(t=>now-t.Value.At>4900||t.Value.Window!=h||t.Value.Pid!=pid||t.Value.Rev!=revision).Select(t=>t.Key).ToArray())tickets.Remove(k);
            if(tickets.Count>=24)tickets.Clear();
            string nonce=Guid.NewGuid().ToString("N");tickets.Add(nonce,new Ticket{At=now,Window=h,Pid=pid,Rev=revision});
            int hot=Hotkey();bool changed=hot!=cfg.ShotKey;
            return new{nonce=nonce,capture=Overlay(),changed=changed,ready=hot!=0&&!changed&&Running(),playing=Players.Playing};
        }
    }
    internal static string Resolve(DeckConfig cfg,string rev,string nonce,string command){
        lock(gate){
            Ticket ticket;
            if(!tickets.TryGetValue(nonce,out ticket))return "stale";
            tickets.Remove(nonce);long now=Now;
            if(now-ticket.At>4900||ticket.Rev!=rev)return "stale";
            if(command=="copy"||command=="save"||command=="cancel"){
                if(!Overlay()||shot!=ticket.Window||GetForegroundWindow()!=shot)return "stale";
                if(!Keys(command=="cancel"?27:512+(command=="copy"?67:83)))return "busy";
                shot=IntPtr.Zero;lastShot=0;return "ok";
            }
            if(Overlay())return "busy";
            var map=cfg.Bindings[cfg.Active];string id;
            if(command=="timer"){

                id="capture";
            }else if(command.StartsWith("hand",StringComparison.Ordinal)){
                int i=command[4]-'0';uint pid;
                var h=GetForegroundWindow();GetWindowThreadProcessId(h,out pid);
                if(ticket.Window!=h||ticket.Pid!=pid||h==IntPtr.Zero||now-lastHand<1500)return "stale";
                string app=App(h);
                if(app==""||(!map.InGames&&Games.IsGame(app))||!Matches(map.OnlyIn[i],app))return "blocked";
                lastHand=now;id=map.Hand[i];
            }else id=map.Quick[command[5]-'0'];
            if(id=="capture")return Capture(cfg.ShotKey);
            return id;
        }
    }
    internal static bool Matches(string filter,string app){
        return String.IsNullOrWhiteSpace(filter)||String.Equals(Games.Normal(filter.Trim()),Games.Normal(app),StringComparison.OrdinalIgnoreCase);
    }
}
