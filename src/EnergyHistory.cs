using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// All intervals are half-open. Never bridge a process restart, large gap or clock change.
internal sealed class EnergyHistory {
    internal sealed class Point {
        public long At;
        public int Level,Temp,Plug,Screen,Link;
        public bool Continuous;
    }
    internal sealed class Interval {
        public long Start,End;
        public Point A,B;
    }
    internal sealed class Report {
        public long From,To,Known,High,Powered,ScreenOff,PowerKnown;
        public int First=-1,Last=-1,Peak=-1000;
        public List<Interval> Lines=new List<Interval>();
        public string Change {get{return First<0?"—":First+"% → "+Last+"%";}}
        public string Temperature {get{return Peak<-500?"—":(Peak/10.0).ToString("0.#")+" °C";}}
    }
    internal static string Duration(long seconds){
        if(seconds<0)return "—";
        if(seconds==0)return "0 мин";
        if(seconds<60)return "< 1 мин";
        return (seconds>=3600?seconds/3600+" ч ":"")+(seconds/60%60)+" мин";
    }
    internal readonly Point[] Samples;
    internal EnergyHistory(Point[] points){Samples=points;}
    internal static EnergyHistory Parse(string data,long now){
        var rows=new List<Point>();
        using(var reader=new StringReader(data??"")){
            string line;
            while((line=reader.ReadLine())!=null){
                if(line.Length>96)continue;
                var cols=line.Trim().Split('|');
                if(cols.Length!=8||cols[0]!="DXE25")continue;
                long stamp;
                if(!long.TryParse(cols[1],NumberStyles.None,CultureInfo.InvariantCulture,out stamp)||
                   stamp>now+90||stamp<now-8*86400||rows.Count>0&&stamp<rows[rows.Count-1].At)continue;
                var v=new int[6];bool valid=true;
                for(int j=0;j<v.Length;j++)valid&=int.TryParse(cols[j+2],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out v[j]);
                if(!valid||v[0]<-1||v[0]>100||(v[1]!=-1000&&v[1]<-500)||v[1]>1100||v[2]<-1||v[2]>15||
                   v[3]<0||v[3]>1||v[4]<0||v[4]>2||v[5]<0||v[5]>1)continue;
                rows.Add(new Point{At=stamp,Level=v[0],Temp=v[1],Plug=v[2],Screen=v[3],Link=v[4],Continuous=v[5]==1});
                if(rows.Count>=1152)break;
            }
        }
        return new EnergyHistory(rows.ToArray());
    }
    // Add a temporary, measured endpoint while the same panel is actively polling.
    // Replace it on refresh. The durable history always comes from Android.
    internal EnergyHistory WithCurrent(Point live){
        if(live==null||Samples.Length==0)return this;
        var last=Samples[Samples.Length-1];
        if(live.At<=last.At||live.At-last.At>1200||last.Screen!=1||last.Link!=1||
           last.Plug!=live.Plug||last.Level!=live.Level||!live.Continuous)return this;
        return new EnergyHistory(Samples.Concat(new[]{live}).ToArray());
    }
    internal Report Read(long from,long to){
        var r=new Report{From=from,To=to};
        Point prev=null;
        foreach(var p in Samples){
            if(prev!=null&&p.Continuous&&p.At-prev.At<=5400&&prev.Level>=0&&p.Level>=0){
                long begin=Math.Max(from,prev.At),end=Math.Min(to,p.At);
                long dt=end-begin;
                if(dt>0){
                    r.Lines.Add(new Interval{Start=begin,End=end,A=prev,B=p});
                    if(r.First<0)r.First=prev.Level;
                    r.Last=prev.Level;r.Peak=Math.Max(r.Peak,prev.Temp);
                    r.Known+=dt;
                    if(prev.Level>90)r.High+=dt;
                    if(prev.Plug>=0)r.PowerKnown+=dt;
                    if(prev.Plug>0)r.Powered+=dt;
                    if(prev.Screen==0)r.ScreenOff+=dt;
                }
            }
            if(p.At>to)break;
            if(p.At>=from){
                if(p.Level>=0){if(r.First<0)r.First=p.Level;r.Last=p.Level;}
                r.Peak=Math.Max(r.Peak,p.Temp);
            }
            prev=p;
        }
        return r;
    }
    internal Report Period(int period,DateTimeOffset now){
        long end=now.ToUnixTimeSeconds();
        if(period==1||period==2)return Read(end-(period==1?1:7)*86400,end);
        DateTime local=now.LocalDateTime;
        DateTime from=local.Date.AddHours(22).AddDays(local.Hour>=22?0:-1);
        return Read(new DateTimeOffset(from).ToUnixTimeSeconds(),Math.Min(end,new DateTimeOffset(from.AddHours(9)).ToUnixTimeSeconds()));
    }
}
