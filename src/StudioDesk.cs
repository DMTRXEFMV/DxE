using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;

internal sealed partial class StudioWindow {
    int deskSlot;
    string spaceThread;
    void OpenSections(string screen){
        if(!SaveChanges())return;
        DeckHost.ShowDesk(screen);
        Say("Сохранено. Страница откроется на подключённой панели.");
    }
    void DeskPage(){
        if(exchange){ExchangePage();return;}
        var x=d.Desk;
        Action<int,int> swap=(a,b)=>{
            string before=x.Blocks[a];x.Blocks[a]=x.Blocks[b];x.Blocks[b]=before;deskSlot=b;Draw();
        };
        L(page,"Секции  /  "+DeckConfig.Titles[d.Active],5,0,228,34,11);
        B(page,"Поменять стороны",245,0,187,35,()=>{x.Reverse=!x.Reverse;Draw();});
        B(page,"Сбросить",440,0,110,35,()=>{x.Blocks=DeskLayout.Order.ToArray();x.Reverse=false;deskSlot=0;Draw();});
        B(page,"На телефон",558,0,145,35,()=>OpenSections("panel"),true);
        L(page,"Узкая  /  4 колонки",5,43,223,27,9,true);
        L(page,"Основная  /  8 колонок",5,198,223,27,9,true);
        var preview=new SurfacePanel{Bounds=R(248,64,454,207),BackColor=C("#101419")};
        page.Controls.Add(preview);
        for(int i=0;i<5;i++){
            int n=i,top=n<3?73+n*41:228+(n-3)*41;
            int lo=n<3?0:3,len=n<3?3:2;
            int kind=Array.IndexOf(DeskLayout.Kinds,x.Blocks[n]);string label=DeskLayout.Names[kind];
            B(page,label,5,top,142,36,()=>{deskSlot=n;Draw();},n==deskSlot);
            B(page,"↑",152,top,37,36,()=>swap(n,lo+(n-lo+len-1)%len));
            B(page,"↓",193,top,37,36,()=>swap(n,lo+(n-lo+1)%len));
            int left=n<3?(x.Reverse?305:5):(x.Reverse?5:155),y=n<3?5+n*67:n==3?5:139;
            var visual=B(preview,label+"\n"+(n<3?"4 × 2":n==3?"8 × 4":"8 × 2"),left,y,n<3?144:294,n==3?128:61,()=>{deskSlot=n;Draw();},n==deskSlot);
            visual.Font=FontAt(10);
            if(n!=deskSlot){visual.BackColor=C("#232931");visual.ForeColor=Color.White;}
        }
        L(page,"Телефон   /   1600 × 720   /   12 × 6",248,277,455,28,9,true);
        L(page,"Заменить виджет",5,321,221,31,9,true);
        Select(DeskLayout.Names,Array.IndexOf(DeskLayout.Kinds,x.Blocks[deskSlot]),5,353,225,j=>{
            var at=Array.IndexOf(x.Blocks,DeskLayout.Kinds[j]);
            if(at>=0)swap(at,deskSlot);
            else{x.Blocks[deskSlot]=DeskLayout.Kinds[j];Draw();}
        });
        L(page,"Нажмите блок для замены. Стрелки меняют порядок внутри его секции. Размер кнопок задаёт сетка.",248,315,454,75,10,true);
        B(page,"Предпросмотр",5,405,225,38,()=>{
            try{
                var file=Path.Combine(Release.Root,"preview-panel.html");
                var prefs=PanelDisplay.Current(d,DeckHost.DisplayKey());
                File.WriteAllText(file,PreviewHtml(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"panel.html")),d,prefs,0,Array.IndexOf(ModeRule.Codes,"panel")),new UTF8Encoding(false));
                Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
            }catch{Say("Не удалось открыть предпросмотр.");}
        });
        B(page,"Шаблоны и перенос",248,405,218,38,()=>{exchange=true;withPaths=false;imported=null;Draw();});
        B(page,"Фокус на телефоне",476,405,226,38,()=>OpenSections("focus"));
    }

    void SpacesPage(){
        var opt=d.Desk;
        var chats=CodexStats.Choices(d).Where(c=>!String.IsNullOrEmpty(c.Thread)).GroupBy(c=>c.Thread).Select(g=>g.First()).ToArray();
        int at=Array.FindIndex(chats,c=>c.Thread==spaceThread);
        if(at<0&&chats.Length>0){at=0;spaceThread=chats[0].Thread;}
        L(page,"Пространство Codex   /   "+DeckConfig.Titles[d.Active],5,1,440,34,11);
        B(page,"Обновить список",493,0,210,35,Draw);
        if(chats.Length>0){
            Select(chats.Select(c=>c.Text).ToArray(),at,5,45,697,j=>{spaceThread=chats[j].Thread;Draw();});
        }else L(page,"Локальных чатов пока нет. Откройте задачу в Codex.",5,45,695,37,10,true);
        var tiles=d.Profiles[d.Active];var allowed=DeskLayout.Available(tiles);
        var selected=opt.Links(spaceThread,tiles).ToList();
        L(page,"Приложения с пульта   /   "+selected.Count+" из 5",5,92,418,34,10);
        B(page,"Настроить пульт",493,91,210,34,()=>Navigate(0));
        if(allowed.Length==0)L(page,"Добавьте на пульт программу, сайт или папку.",5,141,680,38,10,true);
        for(int k=0;k<allowed.Length;k++){
            int slotIndex=allowed[k];int rank=selected.IndexOf(slotIndex);
            string label=(rank>=0?(rank+1)+"  ·  ":"")+tiles[slotIndex].Name;
            var tile=B(page,label,5+k%3*235,135+k/3*45,227,39,()=>{
                if(!selected.Remove(slotIndex))selected.Add(slotIndex);
                if(!opt.Assign(spaceThread,tiles,selected.ToArray())){selected.Remove(slotIndex);Say("Выберите до пяти приложений.");return;}
                Draw();
            },rank>=0);
            tile.Enabled=chats.Length>0;
        }
        L(page,"Набор вернёт открытые окна и перейдёт в выбранный чат. Оставьте одно окно Codex.",5,270,696,39,9,true);
        L(page,"Сеанс фокуса",5,318,150,34,10);
        Select(new[]{"15 минут","25 минут","50 минут"},Array.IndexOf(new[]{15,25,50},opt.Minutes),168,315,147,j=>opt.Minutes=new[]{15,25,50}[j]);
        SmallSwitch("Тишина во время фокуса",365,312,opt.Silence,a=>opt.Silence=a);
        L(page,"Тишина действует на сигналы TaktDex. Вопросы от Codex остаются видны.",5,358,695,32,9,true);
        B(page,"Пространства на телефоне",5,403,337,41,()=>OpenSections("spaces"));
        B(page,"Фокус на телефоне",354,403,348,41,()=>OpenSections("focus"),true);
    }
}
