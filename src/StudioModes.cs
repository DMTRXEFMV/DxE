using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class StudioWindow {
    int ruleStart;
    const int RuleCount=4;
    void AddRule(string exe){
        var items=games.Rules;
        string value=Games.Normal(exe.Trim());
        int n=items.FindIndex(r=>String.Equals(Games.Normal(r.Exe.Trim()),value,StringComparison.OrdinalIgnoreCase));
        if(n<0){
            if(items.Count>=32){Say("Можно назначить до 32 программ.");return;}
            n=items.Count;items.Add(new ModeRule{Exe=value,Page="deck"});
        }
        ruleStart=n/RuleCount*RuleCount;Draw();
        Say(value+".exe   ·   Выберите вкладку и сохраните настройки");
    }
    void ActivePrograms(){
        var menu=new ContextMenuStrip();
        var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        int self;using(var p=Process.GetCurrentProcess())self=p.Id;
        foreach(var p in Process.GetProcesses())using(p)try{
            if(p.Id!=self&&p.MainWindowHandle!=IntPtr.Zero&&!String.IsNullOrEmpty(p.MainWindowTitle))names.Add(p.ProcessName);
        }catch{}
        foreach(string name in names){
            string captured=name;
            menu.Items.Add(name.Replace("&","&&")+".exe",null,(s,e)=>AddRule(captured));
        }
        if(menu.Items.Count==0){Say("Нет доступных окон. Выберите EXE.");menu.Dispose();return;}
        menu.Closed+=(s,e)=>BeginInvoke(new Action(menu.Dispose));menu.Show(page,new Point(Px(362),Px(139)));
    }
    void ModePage(){
        var list=games.Rules;
        ruleStart=Math.Min(ruleStart,Math.Max(0,list.Count-1)/RuleCount*RuleCount);
        Toggle("Переключать панель по активному окну через 3 секунды",4,games.Follow,v=>games.Follow=v);
        L(page,"Игры из раздела «Игры» имеют приоритет. Значок булавки на панели фиксирует вкладку.",5,48,700,41,9,true);
        L(page,"Правила для программ",5,94,320,39,12);
        B(page,"Из запущенных",362,94,184,39,ActivePrograms);
        B(page,"+  EXE",560,94,144,39,()=>{
            var file=ChooseFile("Программа|*.exe");
            if(file!=null)AddRule(Path.GetFileNameWithoutExtension(file));
        });
        L(page,"Имя процесса",5,141,325,27,9,true);
        L(page,"Вкладка на телефоне",362,141,228,27,9,true);
        if(list.Count==0)L(page,"Выберите открытое приложение или укажите его EXE.",5,181,696,44,10,true);
        for(int i=ruleStart;i<Math.Min(ruleStart+RuleCount,list.Count);i++){
            int y=173+(i-ruleStart)*45;
            var row=list[i];
            Input(Games.Normal(row.Exe)+".exe",5,y,340,128,v=>row.Exe=Games.Normal(v.Trim()));
            Select(ModeRule.Titles,Array.IndexOf(ModeRule.Codes,row.Page),362,y,222,j=>row.Page=ModeRule.Codes[j]);
            B(page,"Убрать",599,y,105,34,()=>{list.Remove(row);Draw();});
        }
        L(page,"До 32 правил на этом ПК",5,358,330,35,9,true);
        if(ruleStart>0)B(page,"Назад",362,358,105,33,()=>{ruleStart-=RuleCount;Draw();});
        if(list.Count>RuleCount)L(page,(1+ruleStart/RuleCount)+" / "+((list.Count+RuleCount-1)/RuleCount),484,358,85,33,9,true);
        if(list.Count>ruleStart+RuleCount)B(page,"Далее",599,358,105,33,()=>{ruleStart+=RuleCount;Draw();});
        Toggle("Точка Codex в игре и на заставке · без названий и звука",416,d.Quiet,v=>d.Quiet=v);
    }
}
