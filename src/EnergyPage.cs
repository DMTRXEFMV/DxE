using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed partial class StudioWindow {
    int period=1,graphMinute=-1;
    Caption energyStatus;
    Panel graph;
    EnergyHistory plotted;
    void EnergyPage(){
        var o=d.Monitor;
        string[] names={"За ночь","24 часа","7 дней"};
        for(int i=0;i<names.Length;i++){
            int index=i;
            B(page,names[i],5+i*104,0,97,35,()=>{period=index;Draw();},period==index);
        }
        energyStatus=L(page,"",327,0,375,36,9,true);
        graph=new SurfacePanel{Bounds=R(5,48,699,252),BackColor=back};
        graph.Paint+=(sender,args)=>PaintEnergy(args.Graphics);
        page.Controls.Add(graph);graphMinute=-1;
        Toggle("Монитор · приглушать после 5 мин без действий на ПК и телефоне",319,o.DimIdle,x=>o.DimIdle=x);
        L(page,"Во время игры, видео или отсчёта таймера яркость сохраняется.",5,362,699,31,9,true);
        B(page,"Выбрать 60% / 20%",5,410,222,39,()=>{
            o.Day=60;o.Night=20;o.DimIdle=true;
            Draw();Say("Экономный профиль выбран. Нажмите «Сохранить».");
        });
        L(page,"День "+o.Day+"%   ·   Ночь "+o.Night+"%",242,410,269,39,10,true);
        B(page,"Устройство",521,410,183,39,()=>Navigate(6));
        feedback.Text="От 42 °C действует пауза видео и яркость до 15%.";
    }
    void RefreshEnergyPage(){
        energyStatus.Text=DeckHost.EnergyStatus;
        if(plotted==DeckHost.History&&graphMinute==DateTime.Now.Minute)return;
        plotted=DeckHost.History;graphMinute=DateTime.Now.Minute;
        graph.Invalidate();
    }
    void PaintEnergy(Graphics g){
        Quality(g);
        Round(g,graph.ClientRectangle,13*zoom,Mix(back,surface,.65f),edge,1);
        var r=(plotted??new EnergyHistory(new EnergyHistory.Point[0])).Period(period,DateTimeOffset.Now);
        Color mark=d.Light?C("#187253"):accent;
        Action<string,int,int,int,float,Color> line=(label,x,y,w,font,color)=>
            TypeLine(g,label,FontAt(font),color,R(x,y,w,26));
        line("Заряд",20,10,242,9,muted);
        line("Выше 90% · оценка",276,10,217,9,muted);
        line("Макс. температура",505,10,181,9,muted);
        line(r.Change,20,36,249,14,ink);
        line(r.Known>0?EnergyHistory.Duration(r.High):"—",276,36,216,14,mark);
        line(r.Temperature,505,36,170,14,r.Peak>=420?C(d.Light?"#a94500":"#ffb160"):ink);
        long chartStart=r.From;
        if(period==1&&r.Lines.Count>0)chartStart=Math.Min(r.To-300,r.Lines[0].Start);
        long width=Math.Max(1,r.To-chartStart);
        Func<long,float> xAt=t=>zoom*(20f+658f*(t-chartStart)/width);
        Func<int,float> yAt=v=>zoom*(147f-v*.70f);
        using(var grid=new Pen(Mix(surface,muted,.25f),Math.Max(1,zoom)))
        using(var inkLine=new Pen(mark,2*zoom){LineJoin=LineJoin.Round})
        using(var tempLine=new Pen(d.Light?C("#b56817"):C("#ffb160"),1.6f*zoom)){
            foreach(int value in new[]{0,50,100})g.DrawLine(grid,xAt(chartStart),yAt(value),xAt(r.To),yAt(value));
            foreach(var segment in r.Lines){
                float x1=xAt(segment.Start),x2=xAt(segment.End);
                var a=segment.A;var b=segment.B;
                // Keep the last reading at the right boundary of a clipped interval.
                bool clipped=segment.End<b.At;
                g.DrawLine(inkLine,x1,yAt(a.Level),x2,yAt(clipped?a.Level:b.Level));
                if(a.Temp>=0&&a.Temp<=1000&&b.Temp>=0&&b.Temp<=1000)
                    g.DrawLine(tempLine,x1,yAt(a.Temp/10),x2,yAt((clipped?a.Temp:b.Temp)/10));
            }
        }
        if(r.Known==0){
            string msg=r.First<0?"Нет данных за этот период":"Ждём следующий замер";
            TypeLine(g,msg,FontAt(10),ink,R(20,82,658,27),true);
        }
        Func<long,string> time=t=>DateTimeOffset.FromUnixTimeSeconds(t).LocalDateTime.ToString(period==2?"dd.MM":period==1?"dd.MM  HH:mm":"HH:mm");
        line(time(chartStart),20,149,153,9,muted);
        line("Заряд · %",216,149,108,9,mark);
        line("Температура · °C",337,149,170,9,d.Light?C("#974d00"):C("#ffb160"));
        line(time(r.To),period==1?581:627,149,period==1?113:65,9,muted);
        line("Питание извне  "+(r.PowerKnown>0?EnergyHistory.Duration(r.Powered):"—"),20,181,320,10,ink);
        line("Экран погашен  "+(r.Known>0?EnergyHistory.Duration(r.ScreenOff):"—"),348,181,333,10,ink);
        var hint=period==0?"Ночь 22–07":period==1?"Последние 24 ч":"Последние 7 дней";
        hint+="   ·   По замерам "+EnergyHistory.Duration(r.Known);
        if(r.To-r.From>r.Known)hint+="   ·   Нет данных за "+EnergyHistory.Duration(r.To-r.From-r.Known);
        line(hint,20,213,660,9,muted);
    }
}
