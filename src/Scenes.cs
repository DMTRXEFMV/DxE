using System;
using System.IO;
using System.Threading;
using System.Linq;
using System.Collections.Generic;

// The signed desktop app defines the entire scene catalogue. No URLs or file paths from clients.
internal static class Scenes {
    internal static readonly int[] Ids={1,4,2,5};
    internal static readonly string[] Names={"Ночной дождь","Над Землёй","Перевал","Расплав"};
    static readonly string[] Slugs={"neon","leo","relay","foundry"};
    internal static readonly Dictionary<string,string> Hashes=new Dictionary<string,string>{
        {"neon-wide","8914619F92A57823A924B1DB83620DF2718CEBABC670CA7B2EE5965FD773C698"},
        {"neon-mini","233E54BA1CD316280057520D8666283B00EBFA5D4A6B1B9BB359B04B32EBB271"},
        {"neon-pad","53520D499FE4FA447F640159B66E54BD893A8F7FA28C024332956490AF8B980E"},
        {"leo-wide","20CC01D8DF2F8F291D069737F186AC2C87BE59E476EB34939EDB2A71F61C7B2A"},
        {"leo-mini","5D7F5517B65FE8153D5349EA18C8016132DC4E404D1825CBD42EBF7C526F291C"},
        {"leo-pad","3BBA60B831690A4739651C6E1E94C6AFC65ACE83B202945418335B8D3CF0791F"},
        {"relay-wide","8112369B486E82C9B028A6B4474BFB092AF0E4C55F9E3F06834D9BAC277045F4"},
        {"relay-mini","5A9A3D1F474D94C483D385C2CA4F67646D147B57AEAA0E0C97B13BBAE14E84F6"},
        {"relay-pad","3F5468E70519011F9DBD8BEBF91B5186C9CAF480535CE9D7B9DCF6DAF857686F"},
        {"foundry-wide","C73CEC52E8832CD5768D1B95CEAC3D057B344789212FE327A8EBB9877CFA050C"},
        {"foundry-mini","7F1327470CDD39869F7DF6359E5F763EE7D7B89A5F016D5F24712D40F5520612"},
        {"foundry-pad","902054F764A40BC2C92165AB3E7122B956C4387D7950F3F76C253A86C657AFCD"},
        {"neon-wide24","04FDD1256D0A43BFD23455DDAF4E8F7E791DAA737334A0A49911A7D43665544D"},
        {"neon-mini24","3B76B3093E04628E59C1E90A8268955305ADD6247F30420EA3D5ABCE9EC26789"},
        {"neon-pad24","3C1A6CC9A86F3E5E8F917675845AB61BB88AD359C47D5EA4D84CBA5BBC31903B"},
        {"leo-wide24","903B181008C84B4B7E397D1240854F264C4DD639B83E7D44D92713C35F737591"},
        {"leo-mini24","0587F6B0ACE511AC068D4384D74777FFD313B7EB4679581C158C28CCDBB672D3"},
        {"leo-pad24","9D0D9015C74A3EE20B4F4AEF10179DBC57BFC84BFD69183374FAC7189C7C0085"},
        {"relay-wide24","5BAC510E2ADFA560BC66FE7975DDFBB3427A6B8B8C97CC9B2F734FCF75FC40EC"},
        {"relay-mini24","DE32A7C72118CBE3443DF320DD161EACE6BEA8317984167A33772A675252C99C"},
        {"relay-pad24","B657387A06DD3D4BBA388041F2EE293F684C5889BC0CAF39765A0F019458CAFE"},
        {"foundry-wide24","84763A2C4C6CADB513A6264F608EB6B4BAE5786F5876187673772D442436B41B"},
        {"foundry-mini24","6E678446765F446E9802308C197C2932D9ABB650A5390A4B23EFABF3CB19E356"},
        {"foundry-pad24","3420668FFA8BCB31421C4C04913D83A8851389602DDAE0F071DAB63DBCD83E11"},
        {"neon-wide60","E0CBF9D994221A082FD3129FB97C064E567CA98AA9A5AE74CEC22561568918F5"},
        {"neon-mini60","7E1BDD84842175B348EA2C9B4B79EC73F0CF407187FCC0BE67228BBDF1A1255D"},
        {"neon-pad60","B5FD8AF255B52BEC77DCE151FE5259407E0B2FA05D828A1A4CF162F7E9914AC5"},
        {"leo-wide60","F8D54129398D527E155C0EF704AF4F357EDCF7D21D5FB333529A8C0DC5DEBC28"},
        {"leo-mini60","91160C86C9D1EBAD950A41BDB21BC4400D68968FF857AC713E44EAABB15F6DED"},
        {"leo-pad60","2FDCC1F9FA739C36D069BF784A1FB4CE645DF6500BB4868E0E90013499A966B5"},
        {"relay-wide60","722D42DDFAC2ABF426C7C7688D7C210BA250CAD12F40770BF1F772C90C2C59E5"},
        {"relay-mini60","23CCE18F705A49FEA7AC9434FB9FC5A2940186FF1E98B36A6F1477DB603F2D5B"},
        {"relay-pad60","A5A439C17813A6755AE00D2F57FA809936D65B510B3D9E172FA528D417C9D461"},
        {"foundry-wide60","AFCF345746AAE81597296AAF8D03F8DF4B22A453C4FBE8A24F3E7FA0FB3FB804"},
        {"foundry-mini60","3AB8017CB87AAF6FEF65B6EC3A38F83DE92F63FFE0DFBC11BE1F75775F17CBC3"},
        {"foundry-pad60","F9FEA49C3FB4FC443022B396CB686E26644A5217C073BB347EEB2C6DCBB57279"},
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
        if(i<0||String.IsNullOrEmpty(variant))return null;
        string key=Slugs[i]+"-"+variant;
        return Hashes.ContainsKey(key)?key:null;
    }
    internal static string Catalogue(){
        var values=new Dictionary<string,string>();
        foreach(int id in Ids){
            string slug=Slugs[Array.IndexOf(Ids,id)]+"-";
            foreach(var pair in Hashes.Where(p=>p.Key.StartsWith(slug,StringComparison.Ordinal)))
                values[id+"/"+pair.Key.Substring(slug.Length)]=pair.Value;
            values["poster/"+id]=Download.Hash(Looks.Resource("scene"+id+".png"));
        }
        return new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(values);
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
            if(DateTime.UtcNow<item.Retry)return "offline";
            if(!item.Busy){
                item.Busy=true;item.File=null;
                ThreadPool.QueueUserWorkItem(x=>{
                    string path=null;
                    try{path=Get(name,dir,url=>Download.Scene(url));}catch{}
                    lock(cache){
                        item.Busy=false;item.File=path;
                        if(path==null)item.Retry=DateTime.UtcNow.AddSeconds(35);
                        Monitor.PulseAll(cache);
                    }
                });
                // A verified local file normally finishes within the first request.
                // Release the catalogue lock while hashing. A network fetch runs independently.
                if(item.Busy)Monitor.Wait(cache,250);
            }
            return item.File!=null?item.Id:item.Busy?"wait":"offline";
        }
    }
    internal static string Get(string name,string folder,Func<string,byte[]> fetch){
        string digest=Hashes[name];
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,name+"-"+digest.Substring(0,12)+".mp4");
        if(File.Exists(file)&&new FileInfo(file).Length<=Release.Limit&&Download.Hash(File.ReadAllBytes(file))==digest)return file;
        byte[] bytes=fetch("https://github.com/DMTRXEFMV/TaktDex/releases/download/v2.9.0/"+name+".mp4");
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
