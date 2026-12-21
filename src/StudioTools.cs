using System;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class StudioWindow {
    int toolProfile=-1,toolTab,phraseIndex;
    string selectedClip;
    void ToolsPage(){
        int profile=toolProfile<0?d.Active:toolProfile;
        var opt=d.Tools[profile];
        Select(DeckConfig.Titles,profile,5,1,160,i=>{toolProfile=i;phraseIndex=0;Draw();});
        string[] labels={"Шторка","Звук","Шаблоны","Обмен","Шапка"};
        for(int i=0;i<5;i++){
            int j=i;B(page,labels[i],175+i*107,0,101,36,()=>{toolTab=j;Draw();},i==toolTab);
        }
        if(toolTab==0){
            Toggle("Открывать шторку свайпом вверх от нижнего края",55,opt.Swipe,x=>opt.Swipe=x);
            L(page,"Кнопки   /   "+opt.Ribbon.Length+" из 12",5,102,370,34,11);
            B(page,"Вернуть 8 кнопок",509,101,195,34,()=>{opt.Ribbon=ToolOptions.Actions.Take(8).ToArray();Draw();});
            for(int i=0;i<opt.Ribbon.Length;i++){
                int k=i,x=5+i%2*354,y=144+i/2*44;
                L(page,(i+1).ToString("00"),x,y,28,34,9,true);
                Select(ToolOptions.Names,Array.IndexOf(ToolOptions.Actions,opt.Ribbon[i]),x+31,y,177,n=>{
                    int other=Array.IndexOf(opt.Ribbon,ToolOptions.Actions[n]);
                    if(other>=0)opt.Ribbon[other]=opt.Ribbon[k];
                    opt.Ribbon[k]=ToolOptions.Actions[n];Draw();
                });
                if(i>0)B(page,"↑",x+215,y,39,34,()=>{var a=opt.Ribbon[k];opt.Ribbon[k]=opt.Ribbon[k-1];opt.Ribbon[k-1]=a;Draw();});
                if(i<opt.Ribbon.Length-1)B(page,"↓",x+260,y,39,34,()=>{var a=opt.Ribbon[k];opt.Ribbon[k]=opt.Ribbon[k+1];opt.Ribbon[k+1]=a;Draw();});
                if(opt.Ribbon.Length>1)B(page,"×",x+305,y,39,34,()=>{opt.Ribbon=opt.Ribbon.Where((a,n)=>n!=k).ToArray();Draw();});
            }
            if(opt.Ribbon.Length<12)B(page,"+  Кнопка",5,418,180,36,()=>{
                opt.Ribbon=opt.Ribbon.Concat(ToolOptions.Actions.Except(opt.Ribbon).Take(1)).ToArray();Draw();
            },true);
            feedback.Text="Выбор занятой команды меняет две кнопки местами. Порядок идёт по строкам.";
        }else if(toolTab==1){
            var devices=SessionMixer.Inputs();
            if(!devices.ContainsKey(opt.Input))devices[opt.Input]="Выбранный микрофон недоступен";
            L(page,"Вход Windows   /   микрофон",5,53,695,35,12);
            Select(devices.Values.ToArray(),Array.IndexOf(devices.Keys.ToArray(),opt.Input),5,98,698,i=>opt.Input=devices.Keys.ElementAt(i));
            L(page,"Кнопка отключает выбранный вход во всех приложениях. Индикатор уровня использует системный измеритель. TaktDex не записывает звук.",5,143,698,67,10,true);
            Toggle("Показывать обложку в мини-плеере",229,opt.Covers,x=>opt.Covers=x);
            Toggle("Показывать регулятор громкости плеера",282,opt.PlayerVolume,x=>opt.PlayerVolume=x);
            L(page,"Нажмите «Плеер» в шапке или в шторке. Нажмите на название трека, чтобы выбрать источник и закрепить плеер. Если приложение не найдено в микшере, ползунок управляет громкостью ПК.",5,335,695,108,10,true);
            feedback.Text="Для управления микрофоном жестом откройте «Режимы» → «Жесты и кнопки».";
        }else if(toolTab==2){
            var list=opt.Phrases;phraseIndex=Math.Max(0,Math.Min(phraseIndex,list.Count-1));
            if(list.Count<20)B(page,"+  Шаблон",542,59,160,36,()=>{phraseIndex=list.Count;list.Add(new Phrase("Новая команда","Мои","Продолжи."));Draw();},true);
            if(list.Count==0)return;
            var p=list[phraseIndex];
            Select(list.Select((x,i)=>(i+1)+"   /   "+x.Label).ToArray(),phraseIndex,5,59,393,i=>{phraseIndex=i;Draw();});
            if(phraseIndex>0)B(page,"↑",408,59,57,35,()=>{list.RemoveAt(phraseIndex);list.Insert(--phraseIndex,p);Draw();});
            if(phraseIndex+1<list.Count)B(page,"↓",473,59,57,35,()=>{list.RemoveAt(phraseIndex);list.Insert(++phraseIndex,p);Draw();});
            L(page,"Группа",5,109,270,29,9,true);L(page,"Подпись на панели",313,109,385,29,9,true);
            Input(p.Group,5,141,297,24,x=>p.Group=x);
            Input(p.Label,313,141,390,32,x=>p.Label=x);
            L(page,"Текст для вставки   /   хранится только на ПК",5,191,690,30,10,true);
            var body=new TextBox{Bounds=R(5,229,697,131),Multiline=true,MaxLength=2000,ScrollBars=ScrollBars.Vertical,
                Font=FontAt(11),BorderStyle=BorderStyle.FixedSingle,ForeColor=ink,BackColor=surface,Text=p.Body,AcceptsReturn=true};
            body.TextChanged+=(s,e)=>p.Body=body.Text;page.Controls.Add(body);
            B(page,"Удалить шаблон",5,384,197,35,()=>{list.RemoveAt(phraseIndex);Draw();});
            feedback.Text="На панель передаются группа и подпись. Вставка в Codex без нажатия Enter.";
        }else if(toolTab==3){
            string tag=DeckHost.SharingPanel;
            SmallSwitch("Снимки с панели · до 8",5,51,opt.Shots,x=>{opt.Shots=x;if(!x)opt.KeyboardPanel=null;});
            SmallSwitch("Также с клавиатуры",365,51,opt.Shots&&ToolOptions.Matches(opt.KeyboardPanel,tag),x=>{
                if(!x){opt.KeyboardPanel=null;return;}
                if(tag==""||tag!=DeckHost.SharingPanel){Say("Сначала подключите телефон по USB.");return;}
                opt.Shots=true;opt.KeyboardPanel=tag;
            });
            SmallSwitch("История текста · до 15",5,96,opt.History,x=>{opt.History=x;if(!x)opt.TextPanel=null;});
            bool auto=opt.History&&ToolOptions.Matches(opt.TextPanel,tag);
            SmallSwitch("Автопоказ на этом телефоне",365,96,auto,x=>{
                if(!x){opt.TextPanel=null;return;}
                if(tag==""||tag!=DeckHost.SharingPanel){Say("Сначала подключите телефон по USB.");return;}
                if(MessageBox.Show(this,"Показывать новые копии текста на подключённой панели без подтверждения? Фильтр пропускает некоторые пароли. История остаётся в памяти до блокировки или выхода.",
                    "TaktDex   /   Автопоказ",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
                    opt.History=true;opt.TextPanel=tag;
                }
            });
            string note=auto?"Новые копии текста видны на этой панели. Проверяйте содержимое перед копированием.":"Для ручного показа обновите список и подтвердите передачу фрагмента.";
            L(page,"Lightshot → выделить область → Ctrl+C. Сохранение на диск не создаёт копию. "+note,5,142,694,72,10,true);
            B(page,"Обновить список",5,226,194,35,Draw);
            if(profile!=d.Active){Say("Откройте активный профиль для передачи текста.");return;}
            var rows=Transfers.Texts();
            if(rows.Length>0&&opt.History){
                int k=Math.Max(0,Array.FindIndex(rows,r=>r[0]==selectedClip));
                var row=rows[k];bool sent=row[3]!="";
                Select(rows.Select(x=>x[3]+" "+x[1]+"   "+x[2].Replace("\n"," ").Replace("\r"," ").Substring(0,Math.Min(64,x[2].Length))).ToArray(),k,5,274,698,n=>{selectedClip=rows[n][0];Draw();});
                B(page,sent?"Убрать с телефона":"Передать на телефон",5,326,253,38,()=>{
                    if(sent||MessageBox.Show(this,"Показать этот фрагмент на подключённой панели?\n\n"+row[2],"TaktDex   /   Передача текста",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Transfers.Share(row[0],!sent);
                    Draw();
                },true);
            }
            B(page,"Очистить память TaktDex",464,226,239,35,()=>{if(MessageBox.Show(this,"Забыть все тексты и снимки TaktDex на этом ПК?","TaktDex",MessageBoxButtons.YesNo)==DialogResult.Yes)Transfers.Clear();Draw();});
            L(page,"При блокировке, перезапуске или смене профиля список очищается. Буфер Windows и файлы на диске сохраняются.",5,379,694,75,10,true);
            feedback.Text="Автопоказ привязан к устройству. Фильтр может пропустить пароль.";
        }else{
            L(page,"Показывать, когда событие активно",5,52,679,29,10,true);
            for(int i=0;i<opt.Flags.Length;i++){
                int j=i;B(page,(opt.Flags[i]?"✓   ":"")+ToolOptions.Lights[i],5+i%3*235,92+i/3*48,226,40,()=>{opt.Flags[j]=!opt.Flags[j];Draw();},opt.Flags[i]);
            }
            L(page,"Размер кнопок и текста быстрых действий",5,258,694,35,11);
            Select(new[]{"Авто · по размеру экрана","Компактно","Крупно"},opt.Size,5,308,470,i=>opt.Size=i);
            L(page,"Шапка остаётся одной высоты. Когда места мало, дополнительные индикаторы доступны в шторке.",5,359,690,82,10,true);
        }
    }
}
