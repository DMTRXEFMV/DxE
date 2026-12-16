using System;
using System.IO;
using System.Threading;
using System.Linq;
using System.Collections.Generic;

// The signed desktop app defines the entire scene catalogue. No URLs or file paths from clients.
internal static class Scenes {
    internal static readonly int[] Ids={0,1,4,2,5};
    internal static readonly string[] Names={"Берег","Неон","Орбита","Север","Пульс"};
    static readonly string[] Slugs={"coast","neon","orbit","north","pulse"};
    internal static readonly Dictionary<string,string> Hashes=new Dictionary<string,string>{
        {"coast-mini","DA26F4EE523FBB4498BA82C1599035A4776A21D82A1FCF2C8945C081B8DE2F91"},
        {"neon-mini","9703BB7619B5412101D9FC6FF7A9421BF11DC87C631C951E85561E2D21FF67B7"},
        {"north-mini","B28305CDF63F29C8C9AA08C462CD82B6A358AEA8E9AE8ED0A069EC247E65DF54"},
        {"orbit-mini","38E399C5C327A5BF9787C3688655A33C763E133FFC57F49AA7392C328A5A582E"},
        {"pulse-mini","6B1258E89E5E38A138D62CD1E403BC950DE2D103E59DCB2E00B5F7E84E839F94"},
        {"coast-pad","427F2CA663F1ECA1FE9620A00B8ACB9DB0D23BF9D5931830997B82ACDD564702"},
        {"coast-wide","C0B0698DEE2CFBA06A4907AF1FD0CF2A0B89E6AAAA872059492116256A560A26"},
        {"neon-pad","4363FB224A48044846877495046DCADC98E2D23DFAD1DB4995FD518C164CE41C"},
        {"neon-wide","772C21A5F020855A891E4A322B96F5CE707DF5C34AA4215C752B71672BAB074F"},
        {"north-pad","09C444FC9CD8BE6DA69024ABF4C690D986AED801EC7E912AE9C3AA75AE42BA45"},
        {"north-wide","3DE0CF9BDC39E56BBFEFEC8488A38DBA2F7A3CD7390AE7A92AF5BE592645A853"},
        {"orbit-pad","6DB56BEFF9BC05022D88FC68025223E4154C26BFE58515456574C46D3DCA3244"},
        {"orbit-wide","AC4B22D5B1BD74C57965D0CBC533AA8759D5D9F5B7A58468B387829FC517FF92"},
        {"pulse-pad","61C3330695D5BFDB08AF8B7EA0DA6CE6A38EB30DE6B47954FA12332743946E69"},
        {"pulse-wide","52BF96B8236A59DE557BCD8AD87B4E18965896B0BEFE75631E600D9CA8BA9B81"},
    };
    sealed class Item {
        public string File;
        public string Id=Guid.NewGuid().ToString("N");
        public DateTime Retry;
        public bool Busy;
    }
    static readonly Dictionary<string,Item> cache=new Dictionary<string,Item>();
    static readonly string dir=Path.Combine(Release.Root,"Scenes");
    internal static string Name(int id,string variant){
        int i=Array.IndexOf(Ids,id);
        return i<0||(variant!="wide"&&variant!="pad"&&variant!="mini")?null:Slugs[i]+"-"+variant;
    }
    internal static string Poster(int id){
        if(!Ids.Contains(id))return "";
        var bytes=Looks.Resource("scene"+id+".png");
        return bytes==null?"":"data:image/png;base64,"+Convert.ToBase64String(bytes);
    }
    internal static string Video(string request){
        lock(cache){
            foreach(var x in cache.Values)if(x.Id==request)return x.File;
            return null;
        }
    }
    internal static string Request(int id,string variant){
        var name=Name(id,variant);if(name==null)return "invalid";
        lock(cache){
            Item item;
            if(!cache.TryGetValue(name,out item))cache[name]=item=new Item();
            if(item.File!=null&&File.Exists(item.File))return item.Id;
            if(item.Busy)return "wait";
            if(DateTime.UtcNow<item.Retry)return "offline";
            item.Busy=true;
            ThreadPool.QueueUserWorkItem(x=>{
                string path=null;
                try{path=Get(name,dir,url=>Download.Scene(url));}catch{}
                lock(cache){
                    item.Busy=false;item.File=path;
                    if(path==null)item.Retry=DateTime.UtcNow.AddSeconds(35);
                }
            });
            return "wait";
        }
    }
    internal static string Get(string name,string folder,Func<string,byte[]> fetch){
        string digest=Hashes[name];
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,name+"-"+digest.Substring(0,12)+".mp4");
        if(File.Exists(file)&&new FileInfo(file).Length<=Release.Limit&&Download.Hash(File.ReadAllBytes(file))==digest)return file;
        byte[] bytes=fetch("https://github.com/DMTRXEFMV/DxE/releases/download/v2.7.1/"+name+".mp4");
        if(bytes.Length>Release.Limit||Download.Hash(bytes)!=digest)throw new InvalidDataException("Проверка фона");
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".part";
        try{
            File.WriteAllBytes(tmp,bytes);
            if(File.Exists(file))File.Replace(tmp,file,null);
            else File.Move(tmp,file);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
        return file;
    }
}

// A read-only view of conventional non-fragmented MP4 with moov at EOF.
// Move only the sample table in memory, leaving the user's mdat and file untouched.
internal sealed class FastMovie {
    readonly Stream source;
    readonly long begin;
    readonly byte[] table;
    internal bool Optimized {get{return table!=null;}}
    static uint U32(byte[] a,int i){
        return ((uint)a[i]<<24)|((uint)a[i+1]<<16)|((uint)a[i+2]<<8)|a[i+3];
    }
    static string Kind(byte[] a,int i){return System.Text.Encoding.ASCII.GetString(a,i+4,4);}
    static bool Adjust(byte[] a,int from,int end,int level,long start,long stop,ref bool found){
        string[] levels={"moov","trak","mdia","minf","stbl"};
        for(int i=from;i<end;){
            if(end-i<8)return false;
            int n=(int)U32(a,i);
            if(n<8||n>end-i)return false;
            string kind=Kind(a,i);
            if(kind=="mvex"||kind=="cmov"||kind=="saio"||kind=="iloc")return false;
            if(level<levels.Length&&kind==levels[level]){
                if(!Adjust(a,i+8,i+n,level+1,start,stop,ref found))return false;
            }else if(kind=="stco"||kind=="co64"){
                int w=kind=="stco"?4:8;
                if(level!=5||n<16||(n-16)%w!=0||U32(a,i+12)!=(n-16)/w)return false;
                for(int p=i+16;p<i+n;p+=w){
                    long offset=w==4?U32(a,p):((long)U32(a,p)<<32)|U32(a,p+4);
                    if(offset<start||offset>=stop||(w==4&&offset+a.Length>UInt32.MaxValue))return false;
                    offset+=a.Length;
                    for(int j=w-1;j>=0;j--){a[p+j]=(byte)offset;offset>>=8;}
                    found=true;
                }
            }
            i+=n;
        }
        return true;
    }
    internal FastMovie(Stream f,bool mp4){
        source=f;
        if(!mp4)return;
        long pos=0,first=-1;
        try{
            byte[] hdr=new byte[16];
            for(int i=0;i<64&&pos+8<=f.Length;i++){
                f.Position=pos;
                if(f.Read(hdr,0,8)!=8)return;
                long size=U32(hdr,0);
                if(size==1){
                    if(f.Read(hdr,8,8)!=8)return;
                    size=((long)U32(hdr,8)<<32)|U32(hdr,12);
                    if(size<16)return;
                }
                if(size<8||size>f.Length-pos)return;
                string tag=Kind(hdr,0);
                if(tag=="moov"){
                    if(first<0||pos+size!=f.Length||size>8*1024*1024)return;
                    var buf=new byte[(int)size];f.Position=pos;
                    if(f.Read(buf,0,buf.Length)!=size)return;
                    bool found=false;
                    if(Adjust(buf,0,buf.Length,0,first,pos,ref found)&&found){table=buf;begin=first;}
                    return;
                }
                if(tag=="mdat"){if(first>=0)return;first=pos;}
                else if(tag!="ftyp"&&tag!="free"&&tag!="wide"&&tag!="skip")return;
                pos+=size;
            }
        }finally{f.Position=0;}
    }
    internal void Write(Stream output,long start,long count){
        var b=new byte[65536];
        while(count>0){
            if(table!=null&&start>=begin&&start<begin+table.Length){
                int n=(int)Math.Min(count,begin+table.Length-start);
                output.Write(table,(int)(start-begin),n);
                count-=n;start+=n;continue;
            }
            long offset=start,limit=count;
            if(table!=null){
                if(start<begin)limit=Math.Min(limit,begin-start);
                else offset-=table.Length;
            }
            source.Position=offset;
            while(limit>0){
                int n=source.Read(b,0,(int)Math.Min(limit,b.Length));
                if(n==0)throw new EndOfStreamException();
                output.Write(b,0,n);start+=n;count-=n;limit-=n;
            }
        }
    }
}
