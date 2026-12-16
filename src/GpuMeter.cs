using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

// Only sampled on demand by the visible game screen. PDH supplies per-process engine
// counters; aggregate the same physical engine before taking the busiest one.
internal static class GpuMeter {
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhOpenQuery(string source,UIntPtr data,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode,EntryPoint="PdhAddEnglishCounterW",ExactSpelling=true)]
    static extern uint Add(IntPtr query,string path,UIntPtr data,out IntPtr counter);
    [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll",EntryPoint="PdhGetFormattedCounterArrayW",ExactSpelling=true)]
    static extern uint Read(IntPtr counter,uint flags,ref uint bytes,ref uint count,IntPtr array);
    [StructLayout(LayoutKind.Sequential)]struct Reading {public uint Status;public double Value;}
    [StructLayout(LayoutKind.Sequential)]struct Item {public IntPtr Name;public Reading Number;}
    static IntPtr query,counter;
    static readonly object gate=new object();
    static string rev="";
    static DateTime last;
    static int? current;
    static readonly Queue<int?> history=new Queue<int?>();
    internal static void AddEngine(Dictionary<string,double> totals,string instance,double value){
        if(String.IsNullOrEmpty(instance)||Double.IsNaN(value)||Double.IsInfinity(value)||value<0)return;
        int n=instance.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);
        int end=instance.IndexOf("_engtype_",StringComparison.OrdinalIgnoreCase);
        if(n<0||end<=n)return;
        string key=instance.Substring(n,end-n);
        double total;totals.TryGetValue(key,out total);
        totals[key]=total+value;
    }
    internal static int? Peak(Dictionary<string,double> totals){
        return totals.Count==0?(int?)null:(int)Math.Round(Math.Min(100,totals.Values.Max()));
    }
    static void Close(){
        if(query!=IntPtr.Zero)PdhCloseQuery(query);
        query=counter=IntPtr.Zero;
    }
    static int? ReadOnce(){
        if(query==IntPtr.Zero){
            if(PdhOpenQuery(null,UIntPtr.Zero,out query)!=0)return null;
            if(Add(query,@"\GPU Engine(*)\Utilization Percentage",UIntPtr.Zero,out counter)!=0||PdhCollectQueryData(query)!=0)Close();
            return null;
        }
        if(PdhCollectQueryData(query)!=0){Close();return null;}
        uint bytes=0,n=0;
        const uint format=0x200;
        Read(counter,format,ref bytes,ref n,IntPtr.Zero);
        if(bytes==0||bytes>8*1024*1024)return null;
        int size=(int)bytes;
        var ptr=Marshal.AllocHGlobal(size);
        try{
            if(Read(counter,format,ref bytes,ref n,ptr)!=0)return null;
            int stride=Marshal.SizeOf(typeof(Item));
            if(n>size/stride)return null;
            var totals=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<n;i++){
                var v=(Item)Marshal.PtrToStructure(IntPtr.Add(ptr,stride*i),typeof(Item));
                if(v.Number.Status<=1)AddEngine(totals,Marshal.PtrToStringUni(v.Name),v.Number.Value);
            }
            return Peak(totals);
        }finally{Marshal.FreeHGlobal(ptr);}
    }
    internal static void Retire(){
        if(!System.Threading.Monitor.TryEnter(gate))return;
        try{if(query!=IntPtr.Zero&&(DateTime.UtcNow-last).TotalSeconds>5)Close();}finally{System.Threading.Monitor.Exit(gate);}
    }
    internal static string Poll(string id){
        lock(gate){
            var now=DateTime.UtcNow;
            double seconds=(now-last).TotalSeconds;
            if(id!=rev||seconds>4||seconds<0){
                Close();history.Clear();current=null;rev=id;seconds=1;
            }
            if(seconds>=.82){
                last=now;
                try{current=ReadOnce();}catch{current=null;Close();}
                for(int gap=1;gap<(int)Math.Round(seconds);gap++)history.Enqueue(null);
                history.Enqueue(current);while(history.Count>60)history.Dequeue();
            }
            return new JavaScriptSerializer().Serialize(new{value=current,values=history.ToArray()});
        }
    }
}
