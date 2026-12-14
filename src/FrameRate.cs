using System;
using System.IO.MemoryMappedFiles;
// RTSS shared memory v2. Read only the active PID's published counters; no hook or overlay.
internal static class FrameRate {
    internal static int? Calculate(uint first,uint last,uint frames,uint now){
        uint period=unchecked(last-first),age=unchecked(now-last);
        if(first==0||period==0||period>10000||age>3500||frames==0)return null;
        double fps=1000.0*frames/period;
        return fps<1||fps>5000?(int?)null:(int)Math.Round(fps);
    }
    internal static int? Read(uint pid){
        if(pid==0)return null;
        try{
            using(var m=MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2",MemoryMappedFileRights.Read))
            using(var a=m.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read)){
                if(a.Capacity<20||a.ReadUInt32(0)!=0x52545353||a.ReadUInt32(4)>>16!=2)return null;
                long stride=a.ReadUInt32(8),start=a.ReadUInt32(12),count=a.ReadUInt32(16);
                if(stride<284||start<20||count>4096||start+stride*count>a.Capacity)return null;
                for(int i=0;i<count;i++){
                    long pos=start+i*stride;
                    if(a.ReadUInt32(pos)!=pid)continue;
                    uint t0=a.ReadUInt32(pos+268),t1=a.ReadUInt32(pos+272),frames=a.ReadUInt32(pos+276);
                    if(a.ReadUInt32(pos)!=pid||t1!=a.ReadUInt32(pos+272))return null;
                    return Calculate(t0,t1,frames,unchecked((uint)Environment.TickCount));
                }
            }
        }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        return null;
    }
}
