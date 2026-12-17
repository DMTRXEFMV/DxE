using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Resolve the built-in WinRT projection at runtime. The portable .NET 4.8
// build needs no SDK, PowerShell process or third-party media components.
internal static class Players {
    static object manager;
    static readonly object gate=new object();
    static Dictionary<string,object> handles=new Dictionary<string,object>();
    static DateTime last;
    static object Await(object op,Type t){
        var ext=Type.GetType("System.WindowsRuntimeSystemExtensions, System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089",true);
        var m=ext.GetMethods().First(a=>a.Name=="AsTask"&&a.GetParameters().Length==1&&a.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1");
        var task=(Task)m.MakeGenericMethod(t).Invoke(null,new[]{op});
        if(!task.Wait(800))throw new TimeoutException();
        return task.GetType().GetProperty("Result").GetValue(task,null);
    }
    static Type W(string cls){return Type.GetType("Windows.Media.Control.GlobalSystemMediaTransportControlsSession"+cls+", Windows.Media.Control, ContentType=WindowsRuntime",true);}
    static object Call(object o,string method,params object[] args){return o.GetType().GetMethod(method).Invoke(o,args);}
    static object Get(object o,string key){return o.GetType().GetProperty(key).GetValue(o,null);}
    static bool Has(object controls,string name){return (bool)Get(controls,"Is"+name+"Enabled");}
    static string Text(object o,string property){
        var text=Convert.ToString(Get(o,property))??"";
        return new string(text.Where(c=>!Char.IsControl(c)).Take(100).ToArray());
    }
    static object[] All(){
        if(manager==null)manager=Await(W("Manager").GetMethod("RequestAsync").Invoke(null,null),W("Manager"));
        return ((IEnumerable)Call(manager,"GetSessions")).Cast<object>().Take(12).ToArray();
    }
    internal static string Label(string app){
        var name=app.Split('!')[0].Split('\\').Last().Split('/').Last();
        if(name.IndexOf("chrome",StringComparison.OrdinalIgnoreCase)>=0)return "Chrome";
        if(name.IndexOf("msedge",StringComparison.OrdinalIgnoreCase)>=0)return "Edge";
        if(name.IndexOf("firefox",StringComparison.OrdinalIgnoreCase)>=0)return "Firefox";
        if(name.IndexOf("spotify",StringComparison.OrdinalIgnoreCase)>=0)return "Spotify";
        if(name.IndexOf("yandex",StringComparison.OrdinalIgnoreCase)>=0&&name.IndexOf("music",StringComparison.OrdinalIgnoreCase)>=0)return "Яндекс Музыка";
        if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
        return new string(name.Split('_')[0].Take(36).ToArray());
    }
    internal static object Row(object session,string id,object meta){
        object state=Call(session,"GetPlaybackInfo"),c=Get(state,"Controls");
        bool playing=Text(state,"PlaybackStatus")=="Playing";
        double from=0,to=0,pos=0;
        try{
            var line=Call(session,"GetTimelineProperties");
            from=((TimeSpan)Get(line,"StartTime")).TotalSeconds;
            to=((TimeSpan)Get(line,"EndTime")).TotalSeconds;
            pos=((TimeSpan)Get(line,"Position")).TotalSeconds;
            if(playing){
                var age=DateTimeOffset.UtcNow-(DateTimeOffset)Get(line,"LastUpdatedTime");
                if(age.TotalSeconds>=0&&age.TotalHours<12)pos+=age.TotalSeconds;
            }
        }catch{}
        string title="",artist="";
        if(meta!=null){title=Text(meta,"Title");artist=Text(meta,"Artist");}
        return new{id=id,app=Label(Text(session,"SourceAppUserModelId")),title=title,artist=artist,playing=playing,
            prev=Has(c,"Previous"),next=Has(c,"Next"),toggle=Has(c,playing?"Pause":"Play")||Has(c,"PlayPauseToggle"),
            seek=Has(c,"PlaybackPosition")&&to>from,length=Math.Max(0,to-from),pos=Math.Min(Math.Max(0,to-from),Math.Max(0,pos-from))};
    }
    internal static volatile bool Playing;
    static int probing;
    static DateTime next;
    internal static void CheckPlayback(){
        if(DateTime.UtcNow<next||System.Threading.Interlocked.Exchange(ref probing,1)!=0)return;
        next=DateTime.UtcNow.AddSeconds(3);
        System.Threading.ThreadPool.QueueUserWorkItem(_=>{
            try{lock(gate)Playing=All().Any(s=>Text(Call(s,"GetPlaybackInfo"),"PlaybackStatus")=="Playing");}
            catch{Playing=false;}
            finally{System.Threading.Interlocked.Exchange(ref probing,0);}
        });
    }
    internal static string Read(){
        lock(gate)try{
            var now=DateTime.UtcNow;
            var sessions=All();
            var items=new List<object>();
            var next=new Dictionary<string,object>();
            foreach(var s in sessions)try{
                string id=handles.FirstOrDefault(x=>Object.ReferenceEquals(s,x.Value)).Key??Guid.NewGuid().ToString("N");
                object meta=null;
                if((DateTime.UtcNow-now).TotalMilliseconds<1200)try{
                    meta=Await(Call(s,"TryGetMediaPropertiesAsync"),W("MediaProperties"));
                }catch{}
                items.Add(Row(s,id,meta));next[id]=s;
            }catch{}
            handles=next;last=now;
            return new JavaScriptSerializer().Serialize(new{items=items});
        }catch{manager=null;handles.Clear();return "null";}
    }
    internal static string Command(object session,string command,Func<object,string,object[],bool> send){
        object state=Call(session,"GetPlaybackInfo"),c=Get(state,"Controls");
        bool playing=Text(state,"PlaybackStatus")=="Playing";
        string method=null;
        object[] args=new object[0];
        if(command=="prev"&&Has(c,"Previous"))method="TrySkipPreviousAsync";
        if(command=="next"&&Has(c,"Next"))method="TrySkipNextAsync";
        if(command==(playing?"pause":"play")){
            if(Has(c,playing?"Pause":"Play"))method=playing?"TryPauseAsync":"TryPlayAsync";
            else if(Has(c,"PlayPauseToggle"))method="TryTogglePlayPauseAsync";
        }
        int percent;
        if(command.StartsWith("seek",StringComparison.Ordinal)&&Int32.TryParse(command.Substring(4),out percent)&&
            percent>=0&&percent<=100&&Has(c,"PlaybackPosition")){
            var timeline=Call(session,"GetTimelineProperties");
            long from=((TimeSpan)Get(timeline,"StartTime")).Ticks,to=((TimeSpan)Get(timeline,"EndTime")).Ticks;
            if(to>from){
                method="TryChangePlaybackPositionAsync";
                args=new object[]{from+(long)((to-from)*(percent/100.0))};
            }
        }
        if(method==null)return "disabled";
        return send(session,method,args)?"ok":"failed";
    }
    internal static string Send(string id,string action){
        lock(gate)try{
            object s;
            if((DateTime.UtcNow-last).TotalSeconds>10||!handles.TryGetValue(id,out s)||!All().Any(a=>Object.ReferenceEquals(a,s)))return "missing";
            return Command(s,action,(player,method,args)=>(bool)Await(Call(player,method,args),typeof(bool)));
        }catch{return "failed";}
    }
}
