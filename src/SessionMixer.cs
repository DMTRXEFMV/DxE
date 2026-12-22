using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

// Per-session mixer and explicit endpoint controls. A default output change requires a fresh, explicit selection.
// All COM calls (including releasing references) stay on the same MTA worker per request.
internal static class SessionMixer {
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices {
        void List(int flow,uint mask,out IEndpoints devices);
        void Default(int flow,int role,out IDevice device);
        void Find([MarshalAs(UnmanagedType.LPWStr)]string id,out IDevice device);
    }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEndpoints { void Count(out uint count);void At(uint i,out IDevice device); }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { void Peak(out float value); }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { void Activate(ref Guid iid,uint cls,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object manager);
        void Properties(uint mode,out IStore store); void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
    }
    [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager { void Control(); void Simple(); void List(out ISessions items); }
    [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions { void Count(out int n); void At(int i,out IControl v); }
    [ComImport,Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IControl {void State(out int state);}
    [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDetails {
        void State(out int s);void Name();void SetName();void Icon();void SetIcon();void Group();void SetGroup();
        void Register();void Unregister();void Id();void Instance();void Pid(out uint id);
        [PreserveSig]int SystemSounds();
    }
    [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume {
        void SetVolume(float percent,ref Guid context);void Volume(out float percent);
        void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);
        void Mute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }
    static void ReleaseCom(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
    static void Visit(Action<string,IVolume,bool> receive){
        IDevices devices=null;IDevice device=null;IManager mgr=null;ISessions list=null;
        try{
            devices=(IDevices)new Enumerator();devices.Default(0,1,out device);
            Guid iid=typeof(IManager).GUID;object obj;device.Activate(ref iid,23,IntPtr.Zero,out obj);mgr=(IManager)obj;
            mgr.List(out list);int count;list.Count(out count);
            for(int i=0;i<Math.Min(count,512);i++){
                IControl control=null;
                try{
                    list.At(i,out control);
                    int state;control.State(out state);if(state>1)continue;
                    var info=(IDetails)control;
                    if(info.SystemSounds()!=1)continue;
                    uint id;info.Pid(out id);if(id==0)continue;
                    string name;using(var proc=Process.GetProcessById((int)id))name=proc.ProcessName;
                    if(!String.IsNullOrWhiteSpace(name)&&name.Length<=128)receive(name,(IVolume)control,state==1);
                }catch(COMException){}catch(InvalidCastException){}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                finally{ReleaseCom(control);}
            }
        }finally{ReleaseCom(list);ReleaseCom(mgr);ReleaseCom(device);ReleaseCom(devices);}
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEndpoint {
        void Register();void Unregister();void Channels();void SetDb();void SetScalar(float value,ref Guid context);void GetDb();
        void GetScalar(out float v);
        void SetChannelDb();void SetChannelScalar();void ChannelDb();void ChannelScalar();void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)]out bool value);
    }
    [StructLayout(LayoutKind.Sequential)] struct Key {internal Guid guid;internal int id;}
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Value {
        [FieldOffset(0)]internal ushort kind;[FieldOffset(8)]internal IntPtr text;
    }
    [DllImport("ole32.dll")]static extern int PropVariantClear(ref Value value);
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore { void Count();void At();void Get(ref Key key,out Value value); }
    internal static Dictionary<string,string> Inputs(){return Endpoints(true);}
    internal static Dictionary<string,string> Endpoints(bool input){
        var inputs=new Dictionary<string,string>();
        if(input)inputs[""]="Микрофон Windows по умолчанию";
        IDevices devices=null;IEndpoints list=null;
        try{
            devices=(IDevices)new Enumerator();devices.List(input?1:0,1,out list);
            uint count;list.Count(out count);
            for(uint i=0;i<Math.Min(count,64);i++){
                IDevice d=null;IStore store=null;Value v=new Value();
                try{
                    list.At(i,out d);string id;d.Id(out id);
                    d.Properties(0,out store);
                    var k=new Key{guid=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),id=14};
                    store.Get(ref k,out v);
                    inputs[id]=v.kind==31?Marshal.PtrToStringUni(v.text):"Вход "+(i+1);
                }catch{}finally{PropVariantClear(ref v);ReleaseCom(store);ReleaseCom(d);}
            }
        }catch{}finally{ReleaseCom(list);ReleaseCom(devices);}
        return inputs;
    }
    // Windows desktop PolicyConfig ABI (not guaranteed on every system).
    // Only the two playback roles are changed. Keep the communications default.
    [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class AudioPolicy {}
    [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioPolicy {
        void Mix();void Device();void ResetFormat();void SetFormat();void GetPeriod();void SetPeriod();
        void GetMode();void SetMode();void ReadProperty();void WriteProperty();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
    }
    static string DefaultOutput(int role){
        IDevices devices=null;IDevice d=null;
        try{devices=(IDevices)new Enumerator();devices.Default(0,role,out d);string id;d.Id(out id);return id;}
        catch{return "";}finally{ReleaseCom(d);ReleaseCom(devices);}
    }
    static readonly object outputsGate=new object();
    static Dictionary<string,string> choices=new Dictionary<string,string>();
    static long until;
    internal static string Outputs(string op){
        lock(outputsGate){
            if(op=="outputs"){
                string selected=DefaultOutput(1);choices.Clear();until=DateTime.UtcNow.AddSeconds(40).Ticks;
                var outputs=Endpoints(false).Select(pair=>{
                    string key=Guid.NewGuid().ToString("N");choices[key]=pair.Key;
                    return new{key=key,name=pair.Value,active=pair.Key==selected,volume=Endpoint(false,pair.Key,"")};
                }).ToArray();
                return new JavaScriptSerializer().Serialize(outputs);
            }
            string target;
            if(!choices.TryGetValue(op,out target)||until<DateTime.UtcNow.Ticks||!Endpoints(false).ContainsKey(target))return "stale";
            choices.Clear();
            var old=new[]{DefaultOutput(0),DefaultOutput(1)};
            IAudioPolicy policy=null;
            try{
                policy=(IAudioPolicy)new AudioPolicy();
                for(int i=0;i<2;i++)if(old[i]!=target)policy.SetDefaultEndpoint(target,i);
                if(DefaultOutput(1)!=target)throw new InvalidOperationException();
                return "ok";
            }catch{
                for(int i=0;i<2;i++)try{if(old[i]!=""&&DefaultOutput(i)==target)policy.SetDefaultEndpoint(old[i],i);}catch{}
                return "unsupported";
            }finally{ReleaseCom(policy);}
        }
    }
    internal static object Master(){return Endpoint(false,"","");}
    internal static object Endpoint(bool input,string selected,string action){
        IDevices devices=null;IDevice device=null;object obj=null,meter=null;
        try{
            devices=(IDevices)new Enumerator();
            if(selected!=""){
                if(!selected.StartsWith(input?"{0.0.1.":"{0.0.0.",StringComparison.Ordinal))return null;
                devices.Find(selected,out device);
            }else devices.Default(input?1:0,1,out device);
            Guid iid=typeof(IEndpoint).GUID;device.Activate(ref iid,23,IntPtr.Zero,out obj);
            var volume=(IEndpoint)obj;
            float v,peak=-1;bool mute;int n;Guid ctx=Guid.Empty;
            if(action=="toggle"){volume.GetMute(out mute);volume.SetMute(!mute,ref ctx);}
            else if(action=="mute"||action=="unmute")volume.SetMute(action=="mute",ref ctx);
            else if(action!=""){
                if(!int.TryParse(action,out n)||n<0||n>100)return null;
                volume.SetScalar(n/100f,ref ctx);
            }
            volume.GetScalar(out v);volume.GetMute(out mute);
            if(input&&!mute)try{
                iid=typeof(IMeter).GUID;device.Activate(ref iid,23,IntPtr.Zero,out meter);
                ((IMeter)meter).Peak(out peak);
            }catch{}
            return new{mute=mute,level=(int)Math.Round(100*v),peak=peak<0?-1:(int)Math.Round(100*peak)};
        }catch{return null;}
        finally{ReleaseCom(meter);ReleaseCom(obj);ReleaseCom(device);ReleaseCom(devices);}
    }
    sealed class Level {
        public string Name;
        public bool Active=false,Muted=true;
        public int Value=-1;
    }
    static readonly object gate=new object();
    static readonly string file=Path.Combine(Release.Root,"mixer.json");
    static readonly StringComparer cmp=StringComparer.OrdinalIgnoreCase;
    static List<string> pins;
    static Dictionary<string,string> ids=new Dictionary<string,string>(cmp);
    static DateTime seen;
    internal static bool Toggle(List<string> list,string name){
        if(list.RemoveAll(x=>cmp.Equals(x,name))!=0)return true;
        if(list.Count>=4)return false;
        list.Add(name);return true;
    }
    static void Load(){
        if(pins!=null)return;
        pins=new List<string>();
        try{
            if(File.Exists(file)&&new FileInfo(file).Length<=4096)
                pins=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(file))
                   .Where(n=>!String.IsNullOrWhiteSpace(n)&&n.Length<=128&&n.IndexOfAny(Path.GetInvalidFileNameChars())<0)
                   .Distinct(cmp).Take(4).ToList();
        }catch{}
    }
    internal static string Read(){
        lock(gate){
            Load();
            var levels=new Dictionary<string,Level>(cmp);
            foreach(string name in pins)levels[name]=new Level{Name=name};
            bool ok=true;
            try{
                Visit((name,vol,active)=>{
                    float value;bool muted;vol.Volume(out value);vol.Mute(out muted);
                    Level row;
                    if(!levels.TryGetValue(name,out row))levels[name]=row=new Level{Name=name};
                    row.Value=Math.Max(row.Value,(int)Math.Round(value*100));
                    row.Muted&=muted;row.Active|=active;
                });
            }catch{ok=false;}
            var next=new Dictionary<string,string>(cmp);
            foreach(string n in levels.Keys){
                string key;if(!ids.TryGetValue(n,out key))key=Guid.NewGuid().ToString("N");next[n]=key;
            }
            seen=DateTime.UtcNow;ids=next;
            var rows=levels.Values.OrderBy(r=>pins.Contains(r.Name,cmp)?pins.FindIndex(p=>cmp.Equals(p,r.Name)):4)
                .ThenByDescending(r=>r.Active).ThenBy(r=>r.Name,cmp)
                .Select(r=>new{id=ids[r.Name],name=r.Name,value=r.Value,mute=r.Muted,active=r.Active,pinned=pins.Contains(r.Name,cmp)}).ToArray();
            return new JavaScriptSerializer().Serialize(new{ok=ok,items=rows});
        }
    }
    internal static string Apply(string key,string cmd){
        lock(gate){
            if((DateTime.UtcNow-seen).TotalSeconds>12)return "expired";
            var name=ids.Where(x=>x.Value==key).Select(x=>x.Key).FirstOrDefault();if(name==null)return "expired";
            try{
                if(cmd=="pin"){
                    var list=pins.ToList();
                    if(!Toggle(list,name))return "limit";
                    Directory.CreateDirectory(Release.Root);
                    string tmp=file+".tmp";File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(list));
                    if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
                    pins=list;return "ok";
                }
                int level=0;
                if(cmd!="mute"&&cmd!="unmute"&&(!int.TryParse(cmd,out level)||level<0||level>100))return "invalid";
                int found=0,applied=0;
                Visit((proc,volume,active)=>{
                    if(!cmp.Equals(proc,name))return;
                    found++;Guid ctx=Guid.Empty;
                    if(cmd=="mute"||cmd=="unmute")volume.SetMute(cmd=="mute",ref ctx);
                    else volume.SetVolume(level/100f,ref ctx);
                    applied++;
                });
                return found>0&&found==applied?"ok":"expired";
            }catch{return "failed";}
        }
    }
}
