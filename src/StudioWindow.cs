using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class StudioWindow : Form {
    readonly DeckConfig d;
    readonly GameData games;
    readonly Action<DeckConfig,GameData> apply;
    int tab,slot,game;

    Panel page,bar,clockPreview;
    Button checkRelease;
    int lastMinute=-1;
    Caption feedback,connection,updates,android,deviceSummary,deviceStatus,usb,videoStatus;
    Color back,nav,surface,ink,muted,accent;
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    readonly Timer timer=new Timer{Interval=1200};
    readonly string[] pages={"Пульт","Игры","Заставки","Codex","О TaktDex","Оформление","Устройство","Питание","Режимы","Экраны","Сценарии","Команды","Конструктор","Пространства","Отошёл","Поиск настроек","Главная","Панель телефона","Мониторы ПК","Жесты и уход","Codex","Система","Камера"};
    readonly string[] titles={"Быстрые действия","Игровые профили","Заставки","Codex","О TaktDex","Оформление","Устройство","Питание","Режимы","Экраны","Сценарии","Команды","Конструктор","Пространства","Отошёл","Поиск настроек","Главная","Панель телефона","Мониторы ПК","Жесты и уход","Codex","Система","Камера"};
    static Color C(string code){return ColorTranslator.FromHtml(code);}
    void ResetControls(Control ctrl){
        while(ctrl.Controls.Count>0){
            var obj=ctrl.Controls[0];ctrl.Controls.RemoveAt(0);
            if(obj.HasChildren)ResetControls(obj);
            Button b=obj as Button;if(b!=null&&b.Image!=null)b.Image.Dispose();
            obj.Dispose();
        }
    }
    void Say(string text){feedback.Text=text;feedback.ForeColor=d.Light?ink:accent;}
    static string ChooseFile(string filter){
        using(var f=new OpenFileDialog{Filter=filter,DereferenceLinks=false,CheckFileExists=true,RestoreDirectory=true})return f.ShowDialog()==DialogResult.OK?f.FileName:null;
    }
    public StudioWindow(DeckConfig cfg,GameData g,Action<DeckConfig,GameData> commit){
        d=cfg;games=g;apply=commit;phoneKey=d.PhoneKey();Looks.Style();
        Text="TaktDex   /   Настройки     "+DeckHost.Version();
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        InitialSize();DoubleBuffered=true;timer.Tick+=(s,e)=>RefreshState();timer.Start();Draw();
    }
    protected override void Dispose(bool disposing){
        if(disposing){tips.Dispose();timer.Dispose();ResetControls(this);foreach(var f in fonts.Values)f.Dispose();fonts.Clear();}
        base.Dispose(disposing);
    }
    internal void Navigate(int n){presets217=false;exchange=false;withPaths=false;imported=null;pcAwayPage=false;displayTab=0;screenChoice=0;ClosePrograms();editingFlow=false;editingSchedule=false;editingRule=null;actionSettings=false;showHandLog=false;ruleProfile=-1;dayOptions=false;tab=n;Draw();if(n==7)DeckHost.RefreshEnergy(0);}
    void RefreshState(){
        connection.Text=DeckHost.LiveStatus();
        connection.Dot=true;connection.ForeColor=connection.Text=="Панель подключена"?(d.Light?C("#167553"):C("#85e5c4")):muted;
        if(tab==5&&lastMinute!=DateTime.Now.Minute&&clockPreview!=null){lastMinute=DateTime.Now.Minute;clockPreview.Invalidate();}
        if(tab==6){deviceSummary.Text=DeckHost.PhoneInfo;deviceStatus.Text=DeckHost.MonitorInfo;usb.Text=DeckHost.UsbSummary();}
        if(tab==2)videoStatus.Text=pcAwayPage?DisplayInfo():DeckHost.VideoStatus();
        if(tab==7)RefreshEnergyPage();
        if(tab==14&&presets217)feedback.Text=AwayDesktop.Last217;
        if(tab==14&&!presets217&&awayStatus!=null){
            awayStatus.Text=AwayDesktop.Summary;
            tips.SetToolTip(awayStatus,awayStatus.Text);
            awaySync.Text=!d.Instruments.Sync?"Только на этом устройстве":phoneKey!=d.PhoneKey()||String.IsNullOrEmpty(d.Instruments.Stamp)?"Нажмите «Применить» для передачи по USB":DeckHost.SyncInfo217(d.Instruments.Stamp);
        }
        if(tab==4&&about217==0){
            updates.Text=GitHubUpdates.Status;android.Text=AndroidUpdate.Status;
            checkRelease.Text=GitHubUpdates.Restart?"Сохранить и закрыть":"Проверить обновления";
        }
    }
    void Draw(){
        SuspendLayout();tips.RemoveAll();ResetControls(this);
        back=C(d.Light?"#fbfcfe":"#121620");nav=C(d.Light?"#F2F4F8":"#151924");
        surface=C(d.Light?"#e8edf5":"#222939");ink=C(d.Light?"#131a24":"#F3F6FC");
        edge=C(d.Light?"#c5cedd":"#424f64");
        muted=C(d.Light?"#526176":"#afbdd1");accent=C(Looks.Colors[d.Accent]);BackColor=back;
        bar=new SurfacePanel{Bounds=R(0,0,202,613),BackColor=nav};Controls.Add(bar);
        var logo=L(bar,"TaktDex",22,13,157,49,17);
        using(var stream=new MemoryStream(Looks.Resource("logo.png")))using(var image=Image.FromStream(stream))logo.Image=new Bitmap(image);
        var mark=logo.Image;logo.Disposed+=(s,e)=>mark.Dispose();
        int[] menu217={16,15,17,18,19,20,1,21,6,4};
        string[] groups={"Главная","Поиск   Ctrl+F","Панель телефона","Мониторы ПК","Жесты и уход","Codex","Игры и правила","Система","Диагностика","О TaktDex"};
        int[] glyphs={0,3,10,9,12,3,1,5,11,4};
        for(int i=0;i<menu217.Length;i++){
            int j=menu217[i];bool active=j==tab||j==17&&(new[]{0,5,9,12}.Contains(tab)||tab==2&&!pcAwayPage)||j==18&&tab==2&&pcAwayPage||j==19&&new[]{8,14,22}.Contains(tab)||j==20&&new[]{3,10,13}.Contains(tab)||j==21&&new[]{7,11}.Contains(tab);
            var b=B(bar,groups[i],9,62+i*41+(i==9?9:0),183,38,()=>{if(j==1)flightEditor=true;Navigate(j);},active);
            b.Glyph=glyphs[i];b.BackColor=active?Mix(nav,ink,d.Light?.075f:.055f):nav;
            b.ForeColor=active?(d.Light?ink:accent):muted;
        }
        var rule=new Panel{Bounds=R(19,491,163,1),BackColor=Mix(nav,ink,.12f)};bar.Controls.Add(rule);
        L(bar,Environment.MachineName,20,500,176,32,10);
        connection=L(bar,"",20,534,177,28,8.5f,true);L(bar,"v"+DeckHost.Version()+"  ·  USB",20,566,172,26,9,true);
        if(tab==1)B(this,flightEditor?"К клавишам":"Приборы",588,19,174,35,()=>{flightEditor=!flightEditor;Draw();});
        if(tab==8)B(this,actionSettings?"К режимам":"Жесты и кнопки",588,19,174,35,()=>{actionSettings=!actionSettings;showHandLog=false;Draw();});
        L(this,actionSettings?"Жесты и кнопки":picking?"Запущенные программы":tab==0&&editingFlow?"Рабочий сценарий":tab==3&&editingSchedule?"Codex  /  План на день":tab==1&&flightEditor?"Конструктор игр":titles[tab],228,10,348,55,18);
        if(tab==0&&!picking)B(this,editingFlow?"К кнопкам":"Сценарии и окна",588,19,174,35,()=>{editingFlow=!editingFlow;Draw();});
        if(tab==3)B(this,editingSchedule?"К задачам":"План на день",588,19,174,35,()=>{editingSchedule=!editingSchedule;Draw();});
        B(this,d.Light?"Тёмная тема":"Светлая тема",777,19,151,35,()=>{d.Light=!d.Light;StyleChangedNow();}).Glyph=d.Light?9:8;
        page=new SurfacePanel{Bounds=R(223,72,722,464),AutoScroll=true,BackColor=back};Controls.Add(page);
        feedback=L(this,"Изменения кнопок и профилей сохраняются на этом ПК",228,549,515,50,9,true);
        if(picking){
            feedback.Text=DeckConfig.Titles[d.Active]+"  /  Кнопка "+(slot+1).ToString("00")+"  ·  Выберите программу по названию или EXE";
            B(this,"Отмена",753,550,175,44,BackToDeck);
        }else B(this,tab==14?"Применить":"Сохранить",753,550,175,44,Save,true);
        switch(tab){case 16:case 17:case 18:case 19:case 20:case 21:Hub217();break;case 22:Camera217();break;case 0:Deck();break;case 14:UnifiedAway();break;case 15:Find217();break;case 1:if(flightEditor)InstrumentsPage();else Game();break;case 2:Art();break;case 3:Codex();break;case 4:About217();break;case 5:StylePage();break;case 6:DevicePage();break;case 7:EnergyPage();break;case 8:if(actionSettings)ActionsPage();else ModePage();break;case 9:ScreenPage();break;case 10:DayPage();break;case 11:ToolsPage();break;case 12:DeskPage();break;case 13:SpacesPage();break;}
        RefreshState();ResumeLayout(true);
        Invalidate(true);
    }
    void Save(){SaveChanges();}
    bool SaveChanges(){
        try{if(d.Instruments.Sync&&(d.PhoneKey()!=phoneKey||String.IsNullOrEmpty(d.Instruments.Stamp)&&tab==14))d.Instruments.Stamp=Guid.NewGuid().ToString("N");apply(DeckConfig.Read(d.Json()),new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<GameData>(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(games)));phoneKey=d.PhoneKey();Say("Настройки сохранены. Панель обновится по USB.");return true;}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"TaktDex",MessageBoxButtons.OK,MessageBoxIcon.Information);return false;}
    }
    void StyleChangedNow(){
        try{DeckHost.SaveAppearance(d);Draw();Say("Оформление сохранено и передано панели.");}
        catch(Exception ex){Say(ex.Message);}
    }
    void Swap(int a,int b){
        var tiles=d.Profiles[d.Active];var temp=tiles[a];tiles[a]=tiles[b];tiles[b]=temp;slot=b;Draw();
    }
    static string Fallback(Tile t){return t.Kind=="url"?"↗":t.Kind=="off"?"+":"•";}
    bool editingFlow;
    void BeginFlow(){
        var old=d.Profiles[d.Active][slot];
        var first=WorkSet.Allowed(old.Kind)?old:DeckConfig.Builtin("codex");
        if(old.Kind!="workflow")d.Profiles[d.Active][slot]=new Tile("Начать работу","workflow"){Steps=new[]{first},Tab="keep"};
        editingFlow=true;Draw();
    }
    void FlowPage(){
        var tile=d.Profiles[d.Active][slot];
        L(page,DeckConfig.Titles[d.Active]+"  /  Кнопка "+(slot+1).ToString("00"),5,0,215,31,10);
        if(tile.Kind!="workflow"){
            L(page,"Одно нажатие откроет до четырёх программ и папок. Выберите последнее окно и вкладку панели.",5,48,668,62,11,true);
            B(page,"Создать сценарий на этой кнопке",5,130,365,43,BeginFlow,true);
            L(page,"Сценарий заменит «"+tile.Name+"» после сохранения.",5,186,692,46,10,true);
        }else{
            Input(tile.Name,232,0,265,22,s=>tile.Name=s);
            L(page,"Действия  /  из раскладки, EXE, ярлык или папка",5,43,542,30,9,true);
            var choices=d.Profiles[d.Active].Where(t=>WorkSet.Allowed(t.Kind)).Concat(
                new[]{"codex","files","downloads","calc","note","telegram","max"}.Select(DeckConfig.Builtin)).ToArray();
            for(int i=0;i<4;i++){
                int k=i,y=78+53*i;
                if(i==tile.Steps.Length){
                    B(page,"+  Добавить действие",5,y,278,36,()=>{tile.Steps=tile.Steps.Concat(new[]{DeckConfig.Builtin("files")}).ToArray();Draw();});
                    break;
                }
                var item=tile.Steps[k];
                L(page,(i+1).ToString("00"),5,y,36,34,10,true);
                Select(new[]{item.Name}.Concat(choices.Select(t=>t.Name)).ToArray(),0,46,y,277,j=>{
                    if(j==0)return;
                    var t=choices[j-1];tile.Steps[k]=new Tile(t.Name,t.Kind){Target=t.Target};Draw();
                });
                Action<string,string> set=(path,kind)=>{
                    if(String.IsNullOrEmpty(path))return;
                    string name=Path.GetFileNameWithoutExtension(path.TrimEnd('\\'));
                    if(String.IsNullOrEmpty(name))name="Папка";
                    tile.Steps[k]=new Tile(name.Substring(0,Math.Min(22,name.Length)),kind){Target=path};Draw();
                };
                B(page,"EXE / ярлык",335,y,136,35,()=>set(ChooseFile("Программы и ярлыки|*.exe;*.lnk"),"exe"));
                B(page,"Папка",483,y,100,35,()=>{using(var f=new FolderBrowserDialog())if(f.ShowDialog()==DialogResult.OK)set(f.SelectedPath,"folder");});
                B(page,"Убрать",595,y,109,35,()=>{
                    tile.Steps=tile.Steps.Where((step,n)=>n!=k).ToArray();
                    if(k<tile.Final||tile.Final>=tile.Steps.Length)tile.Final--;Draw();
                }).Enabled=tile.Steps.Length>1;
            }
            L(page,"Последним открыть окно",5,288,342,28,9,true);
            L(page,"Вкладка на панели",365,288,334,28,9,true);
            Select(tile.Steps.Select((s,i)=>(i+1)+"  /  "+s.Name).ToArray(),tile.Final,5,320,338,j=>tile.Final=j);
            Select(ModeRule.Titles,Array.IndexOf(ModeRule.Codes,tile.Tab),365,320,339,j=>tile.Tab=ModeRule.Codes[j]);
        }
        Toggle("Показывать на панели заголовки окон и названия баз 1С",376,d.WindowTitles,x=>d.WindowTitles=x);
        L(page,"Удерживайте «Пульт» для выбора одного из трёх последних окон.",5,422,697,32,9,true);
    }
    void Deck(){
        if(editingFlow){FlowPage();return;}
        if(picking){Programs();return;}
        for(int i=0;i<2;i++){int j=i;B(page,i==0?"Работа":"Дом",5+i*174,4,166,35,()=>{d.Active=j;slot=0;Draw();},i==d.Active);}
        B(page,"Из запущенных",365,4,339,35,OpenPrograms);
        Tile tile=d.Profiles[d.Active][slot];
        for(int i=0;i<9;i++){
            int j=i;var t=d.Profiles[d.Active][i];
            var btn=B(page,t.Name,5+115*(i%3),60+103*(i/3),108,96,()=>{slot=j;Draw();});
            btn.Font=FontAt(9.4f);btn.Image=Looks.Picture(t);btn.TextImageRelation=TextImageRelation.ImageAboveText;
            if(btn.Image==null)btn.Text=Fallback(t)+"\n"+t.Name;
            if(slot==i){btn.FlatAppearance.BorderSize=2;btn.FlatAppearance.BorderColor=d.Light?ink:accent;}
            btn.AllowDrop=true;var downPoint=Point.Empty;
            btn.MouseDown+=(s,e)=>downPoint=e.Location;
            btn.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left&&Math.Abs(downPoint.X-e.X)+Math.Abs(downPoint.Y-e.Y)>10)btn.DoDragDrop(j,DragDropEffects.Move);};
            btn.DragEnter+=(s,e)=>{if(e.Data.GetDataPresent(typeof(int)))e.Effect=DragDropEffects.Move;};
            btn.DragDrop+=(s,e)=>{if(e.Data.GetDataPresent(typeof(int))){int a=(int)e.Data.GetData(typeof(int));if(a>=0&&a<9)Swap(a,j);}};
        }
        L(page,"Перетаскивайте кнопки для перестановки",5,372,346,32,9,true);
        B(page,d.Labels?"Подписи  •  вкл":"Подписи  •  выкл",5,412,166,37,()=>{d.Labels=!d.Labels;Draw();});
        B(page,d.Arrows?"Стрелки  •  вкл":"Стрелки  •  выкл",179,412,164,37,()=>{d.Arrows=!d.Arrows;Draw();});
        L(page,"Кнопка "+(slot+1).ToString("00")+"  /  Действие",365,54,332,29,10);
        Select(DeckConfig.Names,Array.IndexOf(DeckConfig.Kinds,tile.Kind),365,89,339,k=>{
            if(DeckConfig.Kinds[k]=="workflow"){BeginFlow();return;}
            if(DeckConfig.Kinds[k]=="app"){OpenPrograms();return;}
            d.Profiles[d.Active][slot]=DeckConfig.Builtin(DeckConfig.Kinds[k]);Draw();
        });
        L(page,"Подпись",365,128,337,27,9,true);
        Input(tile.Name,365,157,339,22,s=>{tile.Name=s;});
        bool site=tile.Kind=="url",folder=tile.Kind=="folder";
        if(tile.Kind=="workflow"){
            B(page,"Изменить сценарий",365,226,339,41,BeginFlow);
            L(page,"Действий · "+tile.Steps.Length+"   /   "+ModeRule.Titles[Array.IndexOf(ModeRule.Codes,tile.Tab)],365,270,338,34,9,true);
        }else if(tile.Kind=="app"){
            L(page,"Приложение Windows",365,201,336,27,9,true);
            L(page,tile.Target,365,229,339,65,10);
        }else if(site||folder||tile.Kind=="exe"){
            L(page,site?"Адрес сайта":"Путь на этом ПК",365,201,336,27,9,true);
            Input(tile.Target,365,228,339,2048,s=>{tile.Target=s;tile.IconPath=null;});
            B(page,site?"Получить значок с сайта":folder?"Выбрать папку":"Выбрать EXE или ярлык",365,269,339,39,()=>{
                if(site){
                    string target=tile.Target;Say("Запрос favicon.ico…");
                    System.Threading.ThreadPool.QueueUserWorkItem(x=>{
                        string msg="Значок загружен";try{Looks.DownloadIcon(target);}catch{msg="Значок недоступен. Можно выбрать файл.";}
                        try{BeginInvoke(new Action(()=>{if(!IsDisposed&&tab==0&&tile.Target==target){Draw();Say(msg);}}));}catch{}
                    });return;
                }
                string f=null;
                if(folder){using(var dlg=new FolderBrowserDialog())if(dlg.ShowDialog()==DialogResult.OK)f=dlg.SelectedPath;}
                else f=ChooseFile("Программы и ярлыки|*.exe;*.lnk");
                if(f!=null){tile.Target=f;tile.IconPath=null;string n=Path.GetFileNameWithoutExtension(f);tile.Name=n.Substring(0,Math.Min(22,n.Length));Draw();}
            });
        }
        L(page,"Значок",365,320,330,28,9,true);
        B(page,"PNG или ICO",365,353,167,38,()=>{var f=ChooseFile("Значок|*.png;*.ico");if(f!=null){tile.IconPath=f;Draw();}});
        B(page,"Автоматически",540,353,164,38,()=>{tile.IconPath=null;Draw();});
        L(page,"Пути к программам остаются на ПК.",365,400,338,53,9,true);
    }
    static string Product(string file,string fallback){
        string title=null;try{title=FileVersionInfo.GetVersionInfo(file).ProductName;}catch{}
        if(String.IsNullOrWhiteSpace(title)||title=="Unreal Engine"||title=="Unity")title=fallback;
        title=title.Trim();return title.Substring(0,Math.Min(48,title.Length));
    }
    void ChooseGame(string exe,string title){
        exe=Games.Normal(Path.GetFileName(exe));
        int exists=games.Maps.FindIndex(g=>String.Equals(Games.Normal(g.Exe),exe,StringComparison.OrdinalIgnoreCase));
        if(exists>=0)game=exists;else{
            games.Maps.Add(new GameMap{Exe=exe,Title=title});game=games.Maps.Count-1;
        }
        Draw();
    }
        bool flightEditor=true;
    int page217=-1,card217,visit217,about217;
    static readonly string[] games217={"Kerbal Space Program 1","No Man’s Sky","Автогонки"};
    static readonly string[] tabs217="Орбита Старт Посадка Карта Навибол Маршрут Ресурсы Базы Трасса Телеметрия Время".Split(' ');
    static readonly string[][] values217={"Высота Скорость Апоцентр Перицентр Топливо Тангаж Снижение Широта Курс Крен Долгота".Split(' '),"Система Прыжки Базы Станции Углерод Феррит Кислород Пройдено".Split(' '),"Скорость Позиция Круг Дельта Передача Обороты Сектор Время Лучший".Split(' ')};
    void InstrumentsPage(){
        var x=d.Instruments;int k=x.Game,lo=new[]{0,5,8}[k],count=k==0?5:3;
        if(page217<lo||page217>=lo+count)page217=x.Start[k];
        var p=x.Pages[page217];var names=values217[k];
        Select(games217,k,5,0,258,i=>{x.Game=i;page217=x.Start[i];Draw();});
        Select(tabs217.Skip(lo).Take(count).ToArray(),page217-lo,275,0,174,i=>{page217=lo+i;Draw();});
        B(page,x.Start[k]==page217?"Закреплено":"Открывать первой",460,0,237,38,()=>{x.Start[k]=page217;Draw();},x.Start[k]==page217);
        int start=p.Layout==1?5:p.Layout==2?225:188;
        int w=p.Layout==2?78:97;
        var panel=new SurfacePanel{Bounds=R(p.Layout==1?212:5,61,p.Layout==2?210:173,165),BackColor=back};page.Controls.Add(panel);
        panel.Paint+=(sender,args)=>{
           var g=args.Graphics;Quality(g);
           Round(g,panel.ClientRectangle,10*zoom,C("#0c1421"),edge,1);
           var saved=g.Save();g.TranslateTransform(panel.Width/2f,panel.Height*.44f);g.ScaleTransform(zoom,zoom);
           using(var orbit=new Pen(C("#cafa68"),2))using(var axis=new Pen(C("#85a6cc"),1)){
             if(k==1||k==2){
               Point[] pts=k==1?new[]{new Point(-70,31),new Point(-41,-22),new Point(0,18),new Point(32,-40),new Point(71,5)}:new[]{new Point(-55,35),new Point(-73,-17),new Point(-10,-49),new Point(-3,-8),new Point(59,-40),new Point(70,23),new Point(22,39),new Point(-55,35)};
               g.DrawLines(orbit,pts);
               foreach(var pt in pts)g.FillEllipse(Brushes.White,pt.X-3,pt.Y-3,6,6);
             }else if(page217==4){
               g.RotateTransform(-18);g.FillEllipse(Brushes.SteelBlue,-57,-57,114,114);g.FillPie(Brushes.Sienna,-57,-57,114,114,0,180);
               g.DrawLine(Pens.White,-57,0,57,0);
               for(int j=-4;j<=4;j++)if(j!=0)g.DrawLine(Pens.White,-15,j*10,15,j*10);
               g.RotateTransform(18);g.DrawLines(orbit,new[]{new Point(-32,0),new Point(-6,0),new Point(0,7),new Point(6,0),new Point(32,0)});
               g.DrawEllipse(orbit,14,-20,10,10);
             }else if(page217==3){
               for(int j=-3;j<=3;j++){g.DrawLine(axis,j*22,-45,j*22,45);g.DrawLine(axis,-66,j*15,66,j*15);}
               g.FillEllipse(Brushes.GreenYellow,18,11,8,8);
             }else{
               g.RotateTransform(-18);g.DrawEllipse(orbit,-73,-46,146,92);g.FillEllipse(Brushes.SteelBlue,-29,-29,58,58);g.FillEllipse(Brushes.White,-5,-51,10,10);
             }
           }
           g.Restore(saved);TextRenderer.DrawText(g,tabs217[page217],FontAt(10),new Rectangle(0,panel.Height-Px(33),panel.Width,Px(30)),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        };
        for(int i=0;i<4;i++){int j=i;B(page,names[p.Slots[i]],start+i%2*(w+5),61+85*(i/2),w,80,()=>{card217=j;Draw();},card217==j);}
        Select(new[]{"Схема слева","Схема справа","Схема крупно"},p.Layout,5,240,186,i=>{p.Layout=i;Draw();});
        B(page,"‹",204,240,80,38,()=>MoveCard(p,3));B(page,"›",292,240,80,38,()=>MoveCard(p,1));
        L(page,"Карточка "+(card217+1),404,50,266,31,10,true);
        Select(names,p.Slots[card217],404,85,290,i=>{p.Slots[card217]=i;p.ConvertUnits[card217]=false;p.Warn[card217]=0;Draw();});
        int id=p.Slots[card217];
        if((k==0&&new[]{0,1,2,3,6}.Contains(id))||(k==2&&id==0))
            Select(k==2?new[]{"км/ч","м/с"}:id==1||id==6?new[]{"м/с","км/ч"}:new[]{"км","м"},p.ConvertUnits[card217]?1:0,404,138,290,i=>{p.ConvertUnits[card217]=i==1;p.Warn[card217]=0;Draw();});
        L(page,"Порог  ≥   (0 — выкл.)",404,190,290,31,10,true);
        Input(p.Warn[card217].ToString(),404,226,290,8,v=>{int n;if(int.TryParse(v,out n))p.Warn[card217]=n;});
        if(k==1){
          Select(x.Visits.Select((v,i)=>(i+1)+" · "+(v??"Система")).ToArray(),visit217,5,302,179,i=>{visit217=i;Draw();});
          Input(x.Visits[visit217]??"",194,302,160,20,v=>x.Visits[visit217]=v);
          Input(x.Notes[visit217]??"",365,302,327,90,v=>x.Notes[visit217]=v);
          for(int i=2;i<8;i++){int j=i;L(page,names[i],5+(i-2)*116,352,110,30,9,true);Input(x.Inventory[i].ToString(),5+(i-2)*116,384,107,8,v=>{int n;if(int.TryParse(v,out n)&&n>=0)x.Inventory[j]=n;});}
        }else{
          L(page,k==0?"KSP 1   /   kRPC · локальный мост":"Автогонки   /   локальная телеметрия",5,308,680,38,12);
          L(page,"Без источника на телефоне доступен режим «Демо». Нажмите на прибор, чтобы изменить его. Стрелки меняют порядок.",5,352,674,74,10,true);
        }
    }
    void MoveCard(InstrumentPage p,int delta){
      int a=card217,b=(a+delta)%4;
      foreach(Array ar in new Array[]{p.Slots,p.ConvertUnits,p.Warn}){object old=ar.GetValue(a);ar.SetValue(ar.GetValue(b),a);ar.SetValue(old,b);}
      card217=b;Draw();
    }
    string phoneKey;
    Caption awayStatus,awaySync;
    internal bool CanMergeAway(DeckConfig current){
        return current.Active==d.Active&&current.AwayKey()==d.AwayKey()&&
               games.FileFor(3)==Games.Copy().FileFor(3)&&games.FileFor(6)==Games.Copy().FileFor(6);
    }
    internal void MergeAway(DeckConfig current){
        var a=current.Instruments;var b=d.Instruments;
        b.Away=a.Away;b.Delay=a.Delay;b.Dim=a.Dim;b.Scene=a.Scene;b.Pause=a.Pause;b.Stamp=a.Stamp;
        d.PcAway=current.PcAway;d.PcAwayDelay=current.PcAwayDelay;
        d.AwayPlan=DeckConfig.Read(current.Json()).AwayPlan;
        phoneKey=d.PhoneKey();
        if(tab==14||tab==2&&pcAwayPage)Draw();
        Say("«Отошёл» обновлён с телефона");
    }
    bool presets217;
    int slot217;
    void Plan217(){
      var s=d.SceneSets[slot217];
      B(page,"‹  Отошёл",5,0,185,39,()=>{presets217=false;Draw();});
      Select(d.SceneSets.Select((a,i)=>(i+1)+" · "+(a.Name??"Без названия")).ToArray(),slot217,204,0,315,i=>{slot217=i;Draw();});
      B(page,"Тест 60 с",528,0,167,39,()=>{try{AwayDesktop.Preview(d,60);Say("Движение мыши завершит показ.");}catch(Exception ex){Say(ex.Message);}});
      L(page,"Название набора",5,61,320,35,10,true);Input(s.Name??"",5,99,332,38,v=>s.Name=v);
      B(page,"Запомнить текущие мониторы",355,99,341,39,()=>{s.Plan=DeckConfig.Read(d.Json()).AwayPlan;Draw();});
      if(s.Plan==null){L(page,"Выберите фон и размещение на странице мониторов, затем запомните набор.",5,172,661,70,11,true);return;}
      L(page,DisplayPlan.Modes[s.Plan.Mode]+"   /   "+DisplayScene.Names[s.Plan.Items[0].Kind],5,162,454,44,11);
      B(page,"Использовать",480,162,215,40,()=>{d.AwayPlan=DeckConfig.Read(d.Json()).SceneSets[slot217].Plan;Say("Набор загружен. Сохраните изменения.");});
      Toggle("Выбирать при уходе по местному времени",228,s.Enabled,v=>s.Enabled=v);
      string[] hours=Enumerable.Range(0,24).Select(n=>n.ToString("00")+":00").ToArray();
      L(page,"С",5,292,40,36);Select(hours,s.From,50,292,142,i=>s.From=i);
      L(page,"До",212,292,40,36);Select(hours,s.To,260,292,142,i=>s.To=i);
      L(page,"Если интервалы пересекаются, используется первый подходящий набор. Одинаковые часы означают весь день. Показ прерывается мышью или клавиатурой.",5,351,674,84,10,true);
    }
    void UnifiedAway(){
      if(presets217){Plan217();return;}
      var x=d.Instruments;var plan=d.AwayPlan;
      SmallSwitch("Отошёл",5,0,x.Away,v=>x.Away=v);
      SmallSwitch("Пауза в игре",365,0,x.Pause,v=>x.Pause=v);
      var times=Enumerable.Range(1,120).Select(i=>5*i).ToArray();
      SmallSwitch("Синхронизация по USB",5,43,x.Sync,v=>x.Sync=v);
      L(page,"Заставка через",365,43,145,35,10,true);
      Select(times.Select(t=>t+" с").ToArray(),Array.IndexOf(times,x.Delay),514,43,185,i=>x.Delay=times[i]);
      L(page,"Телефон",5,91,154,32,12);
      L(page,"Яркость",169,91,142,32,10,true);
      Select(Enumerable.Range(1,18).Select(n=>n*5+" %").ToArray(),x.Dim/5-1,169,126,133,i=>x.Dim=(i+1)*5);
      L(page,"Заставка",317,91,219,32,10,true);
      int[] ids={1,4,2,5,3,6};
      var choices=Scenes.Names.Concat(new[]{3,6}.Select(id=>String.IsNullOrEmpty(games.FileFor(id))?"Свой "+(id/3)+" · выбрать…":games.Label(id))).ToArray();
      Select(choices,Array.IndexOf(ids,x.Scene),317,126,222,i=>{
          int id=ids[i];
          if((id==3||id==6)&&String.IsNullOrEmpty(games.FileFor(id)))PickMedia(id,true);
          else{x.Scene=id;Draw();}
      });
      B(page,"Свой файл…",550,125,149,36,()=>PickMedia(x.Scene==6?6:x.Scene==3||String.IsNullOrEmpty(games.Image)?3:6,true));
      L(page,"При уходе",5,126,158,35,9,true);
      SmallSwitch("Мониторы ПК",5,178,d.PcAway,v=>d.PcAway=v);
      L(page,"Задержка ПК",365,178,143,35,10,true);
      var delay=DeckConfig.AwayDelays;
      Select(delay.Select(n=>n==0?"Как на телефоне":n+" с").ToArray(),Array.IndexOf(delay,d.PcAwayDelay),514,178,185,i=>d.PcAwayDelay=delay[i]);
      if(plan.Mode!=2)screenChoice=plan.Mode==4?1:0;
      var opt=plan.Items[plan.Index(screenChoice)];
      L(page,"Режим показа",5,218,280,29,10,true);
      L(page,"Заставка",317,218,178,29,10,true);
      if(plan.Mode==2)B(page,"Экран "+(screenChoice+1)+"  ⇄",550,215,149,32,()=>{screenChoice=1-screenChoice;Draw();});
      Select(DisplayPlan.Modes,plan.Mode,5,252,297,i=>{plan.Mode=i;screenChoice=i==4?1:0;ReadyFilm();Draw();});
      Select(DisplayScene.Names,opt.Kind,317,252,222,i=>ChangeFilm(opt,i,true));
      B(page,"Свой файл…",550,251,149,36,()=>ChangeFilm(opt,6,true),true);
      string source=opt.Kind==6?Path.GetFileName(opt.File):opt.Kind==7?Path.GetFileName(opt.Folder):DisplayScene.Names[opt.Kind];
      bool scheduled=d.SceneSets.Any(s=>s.Matches(DateTime.Now.Hour));
      L(page,(scheduled?"Сейчас действует расписание. Базовый фон":"Фон ПК")+" · "+source,5,291,694,31,9.5f,true);
      B(page,"Экраны и условия",5,328,222,39,NavigateDisplays);
      B(page,"Наборы и расписание",238,328,233,39,()=>{presets217=true;Draw();});
      B(page,"Показать 5 с",482,328,217,39,TestDisplays);
      awayStatus=L(page,"",5,371,694,50,9.5f);
      awaySync=L(page,"",5,423,694,32,9,true);
      feedback.Text="Запустите камеру на телефоне. Для показа на ПК нужно питание от сети.";
    }
    void NavigateDisplays(){tab=2;pcAwayPage=true;displayTab=0;Draw();}
    void About217(){
      string[] labels={"Обновления","Что нового","История настроек","Разработчик"};
      for(int i=0;i<4;i++){int j=i;B(page,labels[i],5+i*175,0,169,38,()=>{about217=j;Draw();},about217==i);}
      if(about217==0){UpdateView();return;}
      if(about217==1){
        L(page,"2.17.1   /   «Отошёл» на телефоне и ПК",5,64,692,52,13);
        L(page,"Свой файл для мониторов, общие настройки по USB и журнал показа. Сохранены игровые приборы и навибол KSP 1.",5,122,670,85,11,true);
        L(page,"2.16.0   /   Живые заставки на мониторах и раскладки",5,242,680,50,12);
      }else if(about217==2){
        var file=DeckConfig.Config+".bak";
        L(page,File.Exists(file)?"Предыдущая копия профиля   /   "+File.GetLastWriteTime(file).ToString("g"):"Предыдущей копии пока нет",5,66,683,45,12);
        if(File.Exists(file))B(page,"Вернуть предыдущий профиль",5,142,355,43,()=>{
          try{var prev=DeckConfig.Read(File.ReadAllText(file));if(MessageBox.Show(this,"Заменить настройки панели предыдущей копией? Игровые клавиши останутся текущими.","TaktDex",MessageBoxButtons.YesNo)==DialogResult.Yes){apply(prev,games);Close();}}catch(Exception e){Say(e.Message);}
        });
      }else{
        L(page,"TaktDex   /   DMTRXEFMV     ·     MIT",5,63,680,50,15);
        string[] links={"https://github.com/DMTRXEFMV","https://dmtrxefmv.github.io/","https://github.com/DMTRXEFMV/TaktDex","https://github.com/DMTRXEFMV/TaktDex/issues"};
        for(int i=0;i<4;i++){int j=i;B(page,new[]{"Профиль","Сайт","Репозиторий","Обратная связь"}[i],5,134+i*55,320,41,()=>Process.Start(links[j]));}
        B(page,"Функции и синхронизация",343,134,347,41,()=>Process.Start("https://github.com/DMTRXEFMV/TaktDex/blob/main/docs/FUNCTIONS.md"));
      }
    }
        void Hub217(){
       int[][] groups={new[]{14,1,2,0,3,6},new[]{0,5,9,12,2,11},new[]{14,23,24},new[]{14,8,22,25},new[]{3,10,13},new[]{6,7,11,8}};
       string[] pageNames=pages.Concat(new[]{"Вид мониторов","Расписание","Жесты и кнопки"}).ToArray();
       string[] desc={"Программы и сайты","Профили и приборы","Телефон · фоны и видео","Задачи и лимиты","Версии и разработчик","Цвета и шрифты","USB и режим монитора","Батарея и температура","Правила и режимы","Раскладки и видимость","Уведомления и фокус","Микшер и шторка","Виджеты и секции","Наборы окон","Свой файл, телефон и мониторы","Параметры","","","","","","","Скорость и вибрация","Размещение и эффекты","Наборы и часы","Назначения действий"};
       L(page,tab==16?"Быстрый доступ   /   "+Environment.MachineName:"Выберите группу параметров",5,0,683,44,12,true);
       var items=groups[tab-16];
       for(int i=0;i<items.Length;i++){
         int j=items[i],x=5+350*(i%2),y=58+110*(i/2);
         B(page,pageNames[j],x,y,335,54,()=>Jump217(j));
         L(page,desc[j],x+5,y+57,325,31,10,true);
       }
       if(tab==16)B(page,"Найти настройку    Ctrl+F",5,397,335,42,()=>Navigate(15),true);
    }
    void Jump217(int j){
       if(j==23){NavigateDisplays();displayTab=1;Draw();return;}
       if(j==24){Navigate(14);presets217=true;Draw();return;}
       if(j==25){Navigate(8);actionSettings=true;Draw();return;}
       if(j==1)flightEditor=true;
       Navigate(j);
    }
    void Camera217(){
      var a=d.Instruments;
      Toggle("Задать скорость жестов с ПК",5,a.CameraOverride,v=>a.CameraOverride=v);
      string[] names={"V","Кулак","Указательный вверх","Большой вверх"};
      var times=Enumerable.Range(4,37).Select(v=>(v*50)+" мс").ToArray();
      for(int i=0;i<4;i++){int j=i;L(page,names[i],5,67+i*49,315,38,11);Select(times,a.Holds[j]/50-4,350,67+i*49,246,n=>a.Holds[j]=(n+4)*50);}
      Toggle("Вибрация при распознавании",277,a.Buzz,v=>a.Buzz=v);
      L(page,"Скорость и вибрация применяются при следующем запуске камеры. Рамка, калибровка и разрешение остаются на телефоне.",5,352,672,77,10,true);
    }
    void Find217(){
      var field=Input("",5,2,690,55,v=>{});var list=new Panel{Bounds=R(5,55,697,400),AutoScroll=true,BackColor=back};page.Controls.Add(list);
      Action refresh=()=>{ResetControls(list);int y=0;
        string[] words={"кнопки приложения","приборы навибол ksp nms гонки","обои видео для телефона","лимиты контекст","версия автор разработчик история обновления","цвет шрифт","диагностика связь usb","температура заряд","камера жесты","экран","таймер","звук микрофон","рабочий экран","проекты","свой файл фото видео заставка ПК яркость задержка уход","поиск","домой","панель","мониторы расписание наборы","жесты и уход","codex","система","скорость распознавания вибрация камера"};
        for(int i=0;i<words.Length;i++){int j=i;if((pages[i]+" "+words[i]).ToLowerInvariant().Replace('ё','е').Contains(field.Text.ToLowerInvariant().Trim().Replace('ё','е'))){B(list,pages[i]+"   /   "+words[i],0,y,660,38,()=>{flightEditor=j==1;Navigate(j);});y+=44;}}
      };field.TextChanged+=(s,e)=>refresh();refresh();if(IsHandleCreated)BeginInvoke((Action)(()=>{if(!field.IsDisposed)field.Focus();}));
    }
void Game(){
        var available=games.Maps;
        if(available.Count>0)Select(available.Select(g=>g.Title).ToArray(),game,5,3,288,i=>{game=i;Draw();});
        else L(page,"Добавьте первую игру",5,0,292,40);
        B(page,"+  EXE",304,0,107,39,()=>{
            var f=ChooseFile("Исполняемый файл игры|*.exe");
            if(f!=null)ChooseGame(f,Product(f,Path.GetFileNameWithoutExtension(f)));
        });
        B(page,"Из запущенных",418,0,174,39,()=>{
            var list=new ContextMenuStrip();
            int self;using(var me=Process.GetCurrentProcess())self=me.Id;
            foreach(var p in Process.GetProcesses())using(p)try{
                if(p.MainWindowHandle==IntPtr.Zero||p.Id==self||String.IsNullOrEmpty(p.MainWindowTitle))continue;
                string exe=p.ProcessName,title=exe;
                try{title=Product(p.MainModule.FileName,exe);}catch{}
                list.Items.Add(title+"   ·   "+exe+".exe",null,(s,e)=>ChooseGame(exe,title));
            }catch{}
            if(list.Items.Count==0){Say("Нет доступных окон. Выберите EXE игры.");list.Dispose();return;}
            list.Closed+=(s,e)=>BeginInvoke(new Action(list.Dispose));list.Show(page,new Point(418,40));
        });
        if(available.Count>0){
            B(page,"Удалить",599,0,105,39,()=>{available.RemoveAt(game);game=Math.Max(0,game-1);Draw();});
            GameMap map=available[game];
            L(page,"Название",5,46,339,24,9,true);L(page,"Имя процесса",365,46,336,24,9,true);
            Input(map.Title,5,76,339,48,s=>map.Title=s);
            Input(Games.Normal(map.Exe)+".exe",365,76,339,128,s=>map.Exe=Games.Normal(s.Trim()));
            L(page,"Кнопки работают, пока выбранная игра в фокусе",5,111,697,27,9,true);
            for(int i=0;i<6;i++){
                int k=i,x=5+(i%2)*360,y=141+(i/2)*41;
                Input(map.Captions[i],x,y,248,20,s=>map.Captions[k]=s);
                Select(Games.Keys,Array.IndexOf(Games.Keys,map.Codes[i]),x+254,y,85,j=>map.Codes[k]=Games.Keys[j]);
            }
            Toggle("Выбирать этот профиль по активному окну",266,!map.Disabled,x=>map.Disabled=!x);
        }
        SmallSwitch("FPS из RTSS",5,314,d.Fps,x=>d.Fps=x);
        SmallSwitch("График GPU · весь ПК",369,314,d.Gpu,x=>d.Gpu=x);
        Toggle("Отложить перезапуск во время игры",362,d.WaitGame,x=>d.WaitGame=x);
        L(page,"Если нет данных, виден прочерк. Микшер на панели управляет звуком отдельных программ.",5,412,698,38,9,true);
    }
    bool pcAwayPage;
    void AwayPage(){
        if(displayTab>0){DisplaysPage();return;}
        B(page,"‹  Отошёл",5,0,158,37,()=>Navigate(14));
        L(page,"Отошёл   /   Мониторы",185,0,515,37,13);
        SmallSwitch("Заставка на ПК",5,62,d.PcAway,x=>d.PcAway=x);
        int[] delay={0,5,15,30,60,120,300};
        Select(delay.Select(n=>n==0?"Как на телефоне":n<60?n+" с":(n/60)+" мин").ToArray(),Array.IndexOf(delay,d.PcAwayDelay),444,62,256,j=>d.PcAwayDelay=delay[j]);
        B(page,"Настроить вид",5,117,210,44,()=>{displayTab=1;Draw();},true);
        L(page,DisplayPlan.Modes[d.AwayPlan.Mode]+"  ·  "+DisplayScene.Names[d.AwayPlan.Items[d.AwayPlan.Index(0)].Kind]+"\nСтарт по сигналу телефона после 5 с простоя ПК.",234,106,466,62,9,true);
        SmallSwitch("Не давать ПК уснуть",5,192,d.PcAwayPower,x=>d.PcAwayPower=x);
        L(page,"Только от сети. Заставка не блокирует Windows. Вернуться можно движением мыши.",357,176,343,70,9,true);
        L(page,"Пропускать активные программы через запятую, например POWERPNT.exe, Zoom.exe",5,248,696,33,9,true);
        Input(d.PcAwaySkip??"",5,285,695,240,s=>d.PcAwaySkip=s.Trim());
        B(page,"Проверить на 5 секунд",5,338,304,42,TestDisplays,false);
        L(page,"Пауза в меню TaktDex и на вкладке «Связь».",325,332,378,54,9,true);
        videoStatus=L(page,"",5,402,695,45,11,true);
    }
    void Art(){
        if(pcAwayPage){AwayPage();return;}
        for(int i=0;i<Scenes.Ids.Length;i++){
            int id=Scenes.Ids[i];
            var b=B(page,Scenes.Names[i],5+i*177,0,168,103,()=>{d.Scene=id;Draw();},d.Scene==id);
            b.Image=Looks.Thumb("scene"+id);b.TextImageRelation=TextImageRelation.ImageAboveText;
        }
        for(int i=0;i<2;i++){
            int id=i==0?3:6,y=115+i*44;
            string file=games.FileFor(id);
            B(page,"Свой "+(i+1),5,y,88,35,()=>{if(String.IsNullOrEmpty(file))PickMedia(id);else{d.Scene=id;Draw();}},d.Scene==id);
            Input(games.Label(id),101,y,147,14,v=>{if(id==3)games.Label1=v;else games.Label2=v;});
            L(page,String.IsNullOrEmpty(file)?"Фото или видео":Path.GetFileName(file),260,y,224,35,9,true);
            B(page,"Выбрать",488,y,109,35,()=>PickMedia(id));
            B(page,"Убрать",606,y,98,35,()=>{
                if(id==3)games.Image="";else games.Image2="";
                if(d.Scene==id)d.Scene=1;
                if(d.Instruments.Scene==id)d.Instruments.Scene=1;
                if(d.ArtNight==id)d.ArtNight=-1;
                Draw();
            }).Enabled=!String.IsNullOrEmpty(file);
        }
        int[] all=Scenes.Ids.Concat(new[]{3,6}.Where(i=>!String.IsNullOrEmpty(games.FileFor(i)))).ToArray();
        int[] night=new[]{-1}.Concat(all).ToArray();
        string[] labels=new[]{"Без смены"}.Concat(Scenes.Names).Concat(all.Skip(Scenes.Ids.Length).Select(i=>games.Label(i))).ToArray();
        int[] slides={0,5,15,30,60},idle={0,1,5,10,15,30};
        Func<int,string> minutes=n=>n==0?"Выкл":n+" мин";
        L(page,"При открытии",5,210,143,34,10,true);
        Select(new[]{"Последний фон","Выбранный фон","Случайный фон"},d.ArtStart,158,210,182,i=>d.ArtStart=i);
        L(page,"Ночью · "+d.Days[d.Active].Night+"–7",369,210,145,34,10,true);
        Select(labels,Math.Max(0,Array.IndexOf(night,d.ArtNight)),521,210,183,i=>d.ArtNight=night[i]);
        L(page,"Смена фона",5,251,150,34,10,true);
        Select(slides.Select(minutes).ToArray(),Array.IndexOf(slides,d.ArtSlide),158,251,182,i=>d.ArtSlide=slides[i]);
        L(page,"При простое",369,251,150,34,10,true);
        Select(idle.Select(minutes).ToArray(),Array.IndexOf(idle,d.ArtDelay),521,251,183,i=>d.ArtDelay=idle[i]);
        L(page,"Поля без часов",5,292,150,34,10,true);
        Select(new[]{"Чёрные","Размытие","Графит TaktDex"},d.ArtFill,158,292,182,i=>d.ArtFill=i);
        SmallSwitch("Экономичный режим",369,292,d.ArtEco,x=>d.ArtEco=x);
        SmallSwitch("Движение и видео",5,335,d.Animate,x=>d.Animate=x);
        SmallSwitch("Затемнять ночью",369,335,d.Night,x=>d.Night=x);
        L(page,"Частота видео",5,375,148,34,10,true);
        int[] rates={0,60,30,24};
        Select(new[]{"Максимум","До 60 кадров/с","До 30 кадров/с","До 24 кадров/с"},Array.IndexOf(rates,d.VideoRate),158,375,182,i=>d.VideoRate=rates[i]);
        SmallSwitch("Счётчики задач на фоне",369,375,d.Glance,x=>d.Glance=x);
        videoStatus=L(page,"",5,414,450,44,8.6f,true);
        B(page,"Отошёл  ·  Мониторы",463,418,241,36,()=>Navigate(14));
    }
    void PickMedia(int id,bool away=false){
        string file=ChooseFile("Фото и видео|*.png;*.jpg;*.jpeg;*.mp4;*.webm");
        if(file==null){Draw();return;}
        if(away&&!String.IsNullOrEmpty(games.FileFor(id))&&games.FileFor(id)!=file&&
            MessageBox.Show(this,"Заменить «"+games.Label(id)+"» и в обычных заставках телефона?","TaktDex",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes){Draw();return;}
        if(id==3)games.Image=file;else games.Image2=file;
        if(away)d.Instruments.Scene=id;else d.Scene=id;
        Draw();
    }
    string search="",section="";
    bool editingSchedule;
    void SchedulePage(){
        var o=d.Schedule;
        Toggle("Показывать расход за сегодня в карточке «7 дн.»",6,o.Enabled,x=>o.Enabled=x);
        L(page,"Рабочие дни",5,71,258,33,12);
        int count=0;
        var days=new[]{"Пн","Вт","Ср","Чт","Пт","Сб","Вс"};
        for(int i=0;i<7;i++){
            int flag=1<<i;
            bool enabled=(o.Days&flag)!=0;
            if(enabled)count++;
            B(page,days[i],5+i*101,113,93,42,()=>{
                if(o.Days==flag){Say("Оставьте хотя бы один рабочий день.");return;}
                o.Days^=flag;Draw();
            },enabled);
        }
        L(page,"Дневной план",5,178,696,34,12);
        L(page,"День начинается в 00:00 по времени ПК. План одинаковый с утра до вечера.",5,216,699,38,9,true);
        var card=new SurfacePanel{Bounds=R(5,274,699,101),BackColor=back};
        page.Controls.Add(card);
        card.Paint+=(sender,args)=>{
            var g=args.Graphics;Quality(g);
            Round(g,card.ClientRectangle,13*zoom,surface,edge,1);
            TypeLine(g,"Доля недельного лимита",FontAt(10),muted,R(21,11,330,31));
            TypeLine(g,(100.0/count).ToString("0.#")+"% в день",FontAt(17),d.Light?ink:accent,R(21,39,297,48));
            TypeLine(g,"100% за неделю",FontAt(11),ink,R(348,15,330,31));
            TypeLine(g,"Выбрано дней в неделю · "+count,FontAt(10),muted,R(348,47,331,33));
        };
        L(page,"После сброса недельного лимита считаем расход заново. В выходные плана нет.",5,388,700,31,9,true);
        L(page,"Нажмите на «7 дн.» на телефоне, чтобы узнать расход и остаток на сегодня.",5,423,700,31,9,true);
    }
    void Codex(){
        if(editingSchedule){SchedulePage();return;}
        var sessions=CodexStats.Choices(d);
        var sections=new[]{"Все разделы"}.Concat(sessions.Select(s=>s.Section).Distinct().OrderBy(x=>x)).ToArray();
        int group=Math.Max(0,Array.IndexOf(sections,section));if(group==0)section="";
        L(page,"Поиск",5,0,66,34,10,true);
        Action filter=null;
        Input(search,76,0,226,80,t=>{search=t;if(filter!=null)filter();});
        Select(sections,group,312,0,238,i=>{section=i==0?"":sections[i];filter();});
        B(page,"Обновить",560,0,144,35,Draw);
        var count=L(page,"",43,40,405,32,9,true);
        L(page,"Подпись на телефоне",472,40,228,32,9,true);
        var inputs=new ComboBox[DeckConfig.Slots];
        var lists=new List<CodexStats.Choice>[DeckConfig.Slots];
        for(int i=0;i<inputs.Length;i++){
            int index=i,y=72+i*40;
            var pin=d.Pins[i];
            L(page,"0"+(i+1),5,y,34,34,10,true);
            inputs[i]=Select(new[]{"Не закреплено"},0,43,y,416,k=>{
                if(k==0)d.Pins[index]=null;
                else if(pin==null||pin.File!=lists[index][k-1].File)d.Pins[index]=new CodexPin{File=lists[index][k-1].File};
                Draw();
            });
            inputs[i].DropDownWidth=Px(648);
            if(pin!=null)Input(pin.Label??"",472,y,232,22,t=>pin.Label=t);
            else L(page,d.FillRecent?"Автовыбор":"Свободно",482,y,220,34,10,true);
        }
        filter=()=>{
            var found=sessions.Where(s=>(section==""||section==s.Section)&&
                (s.Title+" "+s.Section+" "+s.Start).IndexOf(search.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).ToArray();
            count.Text="Чаты   ·   "+found.Length+" из "+sessions.Length+"      ●  Работает";
            for(int i=0;i<inputs.Length;i++){
                var pin=d.Pins[i];var box=inputs[i];
                var list=found.Where(s=>!d.Pins.Any(p=>p!=null&&String.Equals(p.File,s.File,StringComparison.OrdinalIgnoreCase))).ToList();
                if(pin!=null)list.Insert(0,sessions.FirstOrDefault(x=>String.Equals(x.File,pin.File,StringComparison.OrdinalIgnoreCase))??
                    new CodexStats.Choice{File=pin.File,Title="Журнал недоступен",Measured="—"});
                lists[i]=list;
                box.BeginUpdate();box.Items.Clear();box.Items.Add("Не закреплено");
                foreach(var c in list)box.Items.Add(c.Text);
                box.SelectedIndex=pin==null?0:1;box.EndUpdate();box.Invalidate();
            }
        };
        filter();
        SmallSwitch("Добавлять задачи за последний час",5,319,d.FillRecent,x=>d.FillRecent=x);
        SmallSwitch("Показывать названия чатов",367,319,d.ShowTitles,x=>d.ShowTitles=x);
        SmallSwitch("Показывать время проверки",5,362,d.ShowTime,x=>d.ShowTime=x);
        SmallSwitch("Предупреждать при 80% контекста",367,362,d.Alerts,x=>d.Alerts=x);
        SmallSwitch("Звук новых ответов на ПК",5,405,d.TaskSound,x=>d.TaskSound=x);
        L(page,"Удерживайте карточку в трекере для действий.",367,405,339,36,9,true);
    }
    void SmallSwitch(string name,int x,int y,bool enabled,Action<bool> set){
        var label=L(page,name,x,y,274,35,9.5f);
        var b=B(page,enabled?"Вкл":"Выкл",x+278,y,56,35,()=>{set(!enabled);Draw();},enabled);
        b.IsSwitch=true;b.Highlight=accent;b.ForeColor=ink;b.BackColor=back;
        b.AccessibleName=name;b.AccessibleRole=AccessibleRole.CheckButton;
        label.Cursor=Cursors.Hand;label.Click+=(s,e)=>b.PerformClick();
    }
    void DevicePage(){
        var o=d.Monitor;
        deviceSummary=L(page,"",5,0,699,35,12);
        deviceStatus=L(page,"",5,35,699,29,9,true);
        B(page,"Разбудить",5,76,220,40,DeckHost.WakePanel,true);
        B(page,"Погасить экран",237,76,221,40,DeckHost.SleepPanel);
        B(page,"Перезагрузить",470,76,234,40,DeckHost.RebootPhone);
        SmallSwitch("Режим «Монитор»",5,134,o.Enabled,x=>o.Enabled=x);
        L(page,"Вне панели",369,134,150,35,10,true);
        Select(new[]{"10 секунд","30 секунд","1 минута","2 минуты","5 минут"},Array.IndexOf(MonitorOptions.Timeouts,o.OutsideSeconds),530,134,174,i=>o.OutsideSeconds=MonitorOptions.Timeouts[i]);
        SmallSwitch("Будить при запуске и по USB",5,187,o.Wake,x=>o.Wake=x);
        SmallSwitch("Гасить при выходе и выкл. ПК",369,187,o.ExitSleep,x=>o.ExitSleep=x);
        SmallSwitch("При блокировке ПК через 15 с",5,230,o.Lock,x=>o.Lock=x);
        SmallSwitch("Синхронизировать со сном ПК",369,230,o.Suspend,x=>o.Suspend=x);
        SmallSwitch("Вернуться к прошлой вкладке",5,273,o.ResumePage,x=>o.ResumePage=x);
        L(page,"Потеря USB",369,273,150,35,10,true);
        Select(new[]{"15 секунд","30 секунд","60 секунд"},Array.IndexOf(new[]{15,30,60},o.Disconnect),530,273,174,i=>o.Disconnect=new[]{15,30,60}[i]);
        var steps=Enumerable.Range(1,20).Select(i=>i*5).ToArray();
        string[] pct=steps.Select(i=>i+" %").ToArray();
        L(page,"Яркость днём",5,326,171,34,10,true);
        Select(pct,Array.IndexOf(steps,o.Day),183,326,156,i=>o.Day=steps[i]);
        L(page,"Ночью · "+d.Days[d.Active].Night+"–7",369,326,157,34,10,true);
        Select(pct,Array.IndexOf(steps,o.Night),530,326,174,i=>o.Night=steps[i]);
        usb=L(page,"",5,371,508,37,9,true);
        B(page,"Вернуть связь",530,371,174,35,()=>{
            if(DeckHost.LiveStatus()=="Сон панели"){Say("Сначала разбудите панель.");return;}
            DeckHost.Reconnect();Say("Проверяю USB и ответ панели…");
        });
        B(page,"Питание и история",411,418,293,37,()=>Navigate(7));
        B(page,"Восстановить настройки сна телефона",5,418,392,37,()=>{
            d.Monitor=new MonitorOptions();Draw();Say("Нажмите «Сохранить» для восстановления настроек сна.");
        });
    }
    void UpdateView(){
        L(page,"Windows   /   "+DeckHost.Version()+"    ·    GitHub Releases    ·    Стабильный канал",5,49,696,41,12);
        updates=L(page,"",5,94,692,34,10,true);
        checkRelease=B(page,"Проверить обновления",5,140,313,40,()=>{
            if(!GitHubUpdates.Restart){DeckHost.CheckUpdate();return;}
            if(checkRelease.Text=="Сохранить и закрыть"&&SaveChanges())Close();
        });
        B(page,"Журнал обновлений",330,140,273,40,()=>{
            var path=GitHubUpdates.LogPath;
            if(!File.Exists(path)){Say("Записи появятся после первой проверки GitHub.");return;}
            try{
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"notepad.exe"),"\""+path+"\""){UseShellExecute=false});
            }catch{Say("Откройте %LOCALAPPDATA%\\DxE\\updates.log");}
        });
        android=L(page,"",5,196,692,47,11);B(page,"Проверить APK по USB",5,247,313,40,DeckHost.CheckPhone);
        L(page,"Состав 2.17.1",5,297,690,37,12);
        L(page,"Windows и интерфейс панели 2.17.1. Android 2.17.0 остаётся совместимым.",5,338,690,64,10,true);
        Toggle("Отложить перезапуск во время игры",412,d.WaitGame,x=>d.WaitGame=x);
    }
    void StylePage(){
        string[] hues={"Мята","Сирень","Абрикос","Лайм","Голубой","Роза","Серебро"};
        L(page,"Акцент    /    "+hues[d.Accent],5,0,696,30,11);
        for(int i=0;i<7;i++){
            int j=i;var b=B(page,"",5+i*100,40,90,43,()=>{d.Accent=j;StyleChangedNow();},d.Accent==j);b.Swatch=true;b.ForeColor=C("#121620");
            b.BackColor=C(Looks.Colors[i]);b.AccessibleName=hues[i];b.Font=FontAt(14,0);
        }
        L(page,"Шрифт интерфейса",5,102,697,31,11);
        var labels=new[]{"Manrope","Exo 2","Roboto Condensed","JetBrains Mono"};
        for(int i=0;i<4;i++){
            int j=i;var b=B(page,"Панель 24\n"+labels[i],5+i*176,146,167,68,()=>{d.Face=j;StyleChangedNow();},d.Face==i);
            b.Font=FontAt(10,i);
        }
        L(page,"Часы",5,228,692,30,11);
        var names=new[]{"Моно","Manrope","Orbitron","Сегменты","Exo 2"};
        for(int i=0;i<5;i++){
            int j=i;var b=B(page,"",5+i*141,269,136,68,()=>{d.Clock=j;StyleChangedNow();},d.Clock==i);
            b.AccessibleName=names[j];b.Content=g=>{
                Clock(g,R(4,4,128,34),j,b.ForeColor);
                TypeLine(g,names[j],FontAt(9,0),b.ForeColor,R(0,38,136,27),true);
            };
        }
        var preview=new SurfacePanel{Bounds=R(5,355,700,99),BackColor=back};page.Controls.Add(preview);
        preview.Paint+=(s,e)=>{
            var g=e.Graphics;Quality(g);
            Round(g,preview.ClientRectangle,13*zoom,C("#101216"),edge,1);
            TypeLine(g,Environment.MachineName,FontAt(13),Color.White,R(22,18,340,65));
            Clock(g,R(376,0,305,96),d.Clock,accent);
        };
        clockPreview=preview;
        feedback.Text="Цвет и шрифты применяются сразу на ПК и телефоне.";
    }
    void Clock(Graphics g,Rectangle bounds,int kind,Color color){
        string text=DateTime.Now.ToString("HH:mm");
        if(kind!=3){using(var brush=new SolidBrush(color))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString(text,FontAt(bounds.Height>50*zoom?38:14,new[]{3,0,4,3,1}[kind]),brush,bounds,format);
            }return;}
        var old=g.Save();float k=Math.Min(bounds.Width/155f,bounds.Height/65f);
        g.TranslateTransform(bounds.Left+(bounds.Width-148*k)/2,bounds.Top+(bounds.Height-54*k)/2);g.ScaleTransform(k,k);
        using(var p=new Pen(color,4)){
            int[,] lines={{6,3,23,3},{26,7,26,23},{26,31,26,47},{6,51,23,51},{3,31,3,47},{3,7,3,23},{6,27,23,27}};
            foreach(char c in text){
                if(c==':'){g.DrawLine(p,4,14,4,19);g.DrawLine(p,4,36,4,41);g.TranslateTransform(12,0);continue;}
                int mask=new[]{63,6,91,79,102,109,125,7,127,111}[c-'0'];
                for(int i=0;i<7;i++)if((mask&(1<<i))!=0)g.DrawLine(p,lines[i,0],lines[i,1],lines[i,2],lines[i,3]);
                g.TranslateTransform(34,0);
            }
        }
        g.Restore(old);
    }
}
