using System;

// A daily target is a share of the weekly quota, fixed for the entire local day.
// Start/End are retained for profiles saved by earlier versions.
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
    internal int Workdays {
        get{int n=0;for(int i=0;i<7;i++)if((Days&(1<<i))!=0)n++;return n;}
    }
    internal sealed class Day {
        public double plan;
        public double? spent;
        public bool work,measuredToday;
        public string sinceReset;
    }
    internal static long Midnight(long now,TimeZoneInfo zone){
        var date=TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(now),zone).Date;
        while(zone.IsInvalidTime(date))date=date.AddMinutes(1);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(date,zone)).ToUnixTimeSeconds();
    }
    internal Day Measure(long now,long measured,long reset,double used,double? opening,TimeZoneInfo zone){
        if(!Enabled||Workdays==0||reset<=measured||reset<=now||reset>253402128000L||
           measured<=0||measured>now+60||reset-measured>604800||used<0||used>100)return null;
        long day=Midnight(now,zone);
        var date=TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(now),zone);
        bool work=(Days&(1<<(((int)date.DayOfWeek+6)%7)))!=0;
        var result=new Day{plan=100.0/Workdays,work=work,measuredToday=measured>=day};
        if(!result.measuredToday)return result;
        if(reset-604800>=day){
            opening=0;
            result.sinceReset=TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(reset-604800),zone).ToString("HH:mm");
        }
        if(used==0)result.spent=0;
        else if(opening.HasValue&&opening.Value>=0&&opening.Value<=used)result.spent=used-opening.Value;
        return result;
    }
}
