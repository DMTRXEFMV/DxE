using System;

// All schedule arithmetic uses the PC's civil time. Only workday equivalents cross USB.
public sealed class WorkSchedule {
    public int Days {get;set;}  // bit 0 = Monday
    public int Start {get;set;}
    public int End {get;set;}
    public bool Enabled {get;set;}
    public WorkSchedule(){Days=31;Start=540;End=1080;Enabled=true;}
    public void Validate(){
        if(Days<1||Days>127||Start<0||End>1440||Start>=End||Start%30!=0||End%30!=0)
            throw new FormatException("Выберите рабочие дни и проверьте начало и конец смены.");
    }
    internal sealed class Span {public double total,elapsed;}
    private double Count(DateTime from,DateTime to){
        double seconds=0;
        for(var date=from.Date;date<=to.Date;date=date.AddDays(1)){
            int day=((int)date.DayOfWeek+6)%7;
            if((Days&(1<<day))==0)continue;
            var a=date.AddMinutes(Start);var b=date.AddMinutes(End);
            if(a<from)a=from;if(b>to)b=to;
            if(b>a)seconds+=(b-a).TotalSeconds;
        }
        return seconds/(60.0*(End-Start));
    }
    internal Span Measure(long measured,long reset,TimeZoneInfo zone){
        if(!Enabled||reset<=measured||reset>253402128000L||measured<=0||reset-measured>604800)return null;
        Func<long,DateTime> local=t=>TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(t),zone).DateTime;
        var begin=local(reset-604800);
        double total=Count(begin,local(reset));
        if(total<=0)return null;
        return new Span{total=total,elapsed=Math.Min(total,Count(begin,local(measured)))};
    }
}
