using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public sealed class ModeRule {
    public string Exe {get;set;}
    public string Page {get;set;}
    internal static readonly string[] Codes={"deck","ai","tracker","analytics","game","art"};
    internal static readonly string[] Titles={"Пульт","Codex","Задачи","Аналитика","Игры","Фон"};
    internal bool Valid(){
        return !String.IsNullOrWhiteSpace(Exe)&&Exe.Length<=128&&Exe.IndexOfAny(Path.GetInvalidFileNameChars())<0
            &&Games.Normal(Exe.Trim()).Length>0&&Codes.Contains(Page);
    }
    internal static void Validate(List<ModeRule> list){
        if(list==null||list.Count>32||list.Any(x=>x==null||!x.Valid())||
            list.Select(x=>Games.Normal(x.Exe.Trim())).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=list.Count)
            throw new FormatException("Проверьте правила. Для каждого EXE можно выбрать один режим.");
    }
    internal static string Target(GameData data,string exe,bool playing){
        if(!data.Follow)return "";
        if(playing)return "game";
        var rule=data.Rules.FirstOrDefault(x=>String.Equals(Games.Normal(x.Exe.Trim()),exe,StringComparison.OrdinalIgnoreCase));
        return rule==null?"":rule.Page;
    }
}
// The phone sees only a page name and a change ticket. Never send titles, PID or paths.
internal sealed class FocusDelay {
    long since;
    string pending,accepted;
    internal string Target="",Ticket="";
    internal void Update(string key,string target,long ticks){
        string id=key+"|"+target;
        if(pending!=id||ticks<since){since=ticks;pending=id;}
        if(accepted==id||ticks-since<TimeSpan.TicksPerSecond*3)return;
        accepted=id;Target=target;Ticket=Guid.NewGuid().ToString("N");
    }
}
