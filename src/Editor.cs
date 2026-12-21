using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Linq;

class Editor: Form {
    readonly Color bg=Color.FromArgb(15,18,26),card=Color.FromArgb(34,40,55),muted=Color.FromArgb(171,182,201),ink=Color.FromArgb(243,246,253);
    readonly Button[] tiles=new Button[9], profiles=new Button[2];
    readonly DeckConfig data;
    readonly Action<DeckConfig> apply;
    Label head,desc,detail;
    ComboBox kind;
    TextBox name,path;
    Button browse,save;
    int pos=0;
    bool loading=false;
    Color Accent {get{return data.Active==0?Color.FromArgb(158,245,220):Color.FromArgb(189,178,255);}}
    Tile Current{get{return data.Profiles[data.Active][pos];}}
    T Add<T>(T c,int x,int y,int w,int h,string title,int size) where T:Control{
        c.Bounds=new Rectangle(x,y,w,h);
        c.ForeColor=ink;c.BackColor=bg;c.Font=new Font("Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel);
        c.Text=title;Controls.Add(c);return c;
    }
    Label L(int x,int y,int w,int h,string text,int size,bool light=false){
        var l=Add(new Label(),x,y,w,h,text,size);l.ForeColor=light?ink:muted;l.TextAlign=ContentAlignment.MiddleLeft;return l;
    }
    Button B(int x,int y,int w,int h,string text,Action click){
        var b=Add(new Button(),x,y,w,h,text,15);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.UseMnemonic=false;b.BackColor=card;b.Cursor=Cursors.Hand;b.Click+=(s,e)=>click();return b;
    }
    TextBox Input(int y){
        var t=Add(new TextBox(),514,y,352,32,"",17);t.BackColor=card;t.BorderStyle=BorderStyle.FixedSingle;return t;
    }
    public Editor(DeckConfig model,Action<DeckConfig> onSave){
        data=model;apply=onSave;
        AutoScaleMode=AutoScaleMode.None;BackColor=bg;Text="TaktDex   /   Настройка панели";
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(896,534);Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var title=L(28,16,222,48,"TaktDex",32,true);title.Font=new Font("Segoe UI",32,FontStyle.Bold,GraphicsUnit.Pixel);
        L(30,65,446,26,"Выберите профиль и кнопку на схеме.",16);
        for(int i=0;i<2;i++){
            int profile=i;
            profiles[i]=B(514+180*i,28,172,46,DeckConfig.Titles[i],()=>{data.Active=profile;pos=0;ShowTile();});
        }
        for(int i=0;i<9;i++){
            int j=i;
            tiles[i]=B(30+(i%3)*151,115+(i/3)*103,142,94,"",()=>{pos=j;ShowTile();});
        }
        head=L(514,103,352,35,"",22,true);
        L(514,148,340,23,"Действие",14);
        kind=Add(new ComboBox(),514,174,352,32,"",17);
        kind.BackColor=card;kind.DropDownStyle=ComboBoxStyle.DropDownList;kind.Items.AddRange(DeckConfig.Names);
        L(514,216,352,22,"Подпись на телефоне",14);name=Input(242);name.MaxLength=22;
        desc=L(514,281,352,23,"",14);path=Input(307);path.MaxLength=2048;
        browse=B(804,305,62,31,"…",Pick);
        detail=L(514,345,352,66,"",14);
        L(30,437,465,65,"После сохранения выбранный профиль будет\\nоткрываться на этом ПК при подключении по USB.".Replace("\\n","\n"),16);
        B(514,449,118,46,"Отмена",Close);
        save=B(644,449,222,46,"Сохранить на этом ПК",Commit);
        kind.SelectedIndexChanged+=(s,e)=>{
            if(loading||kind.SelectedIndex<0)return;
            int k=kind.SelectedIndex;
            Current.Kind=DeckConfig.Kinds[k];Current.Target="";
            Current.Name=k<3?new[]{"Программа","Папка","Сайт"}[k]:DeckConfig.Names[k];
            ShowTile();
        };
        name.TextChanged+=(s,e)=>{if(!loading){Current.Name=name.Text.Trim();PaintButtons();}};
        path.TextChanged+=(s,e)=>{if(!loading)Current.Target=path.Text.Trim();};
        ShowTile();
    }
    void PaintButtons(){
        for(int i=0;i<2;i++){profiles[i].BackColor=i==data.Active?Accent:card;profiles[i].ForeColor=i==data.Active?bg:ink;}
        for(int i=0;i<9;i++){
            var item=data.Profiles[data.Active][i];
            tiles[i].Text=(i+1).ToString("00")+"\n"+(item.Kind=="off"?"—":item.Name);
            tiles[i].BackColor=pos==i?Accent:card;tiles[i].ForeColor=pos==i?bg:ink;
        }
        save.BackColor=Accent;save.ForeColor=bg;
    }
    void ShowTile(){
        loading=true;int k=Array.IndexOf(DeckConfig.Kinds,Current.Kind);
        head.Text="Кнопка "+(pos+1).ToString("00");head.ForeColor=Accent;
        kind.SelectedIndex=k;name.Text=Current.Name;path.Text=Current.Target;
        name.Enabled=k!=16;desc.Visible=path.Visible=k<3;browse.Visible=k<2;path.Width=k<2?280:352;
        desc.Text=k==2?"Адрес сайта":k==1?"Путь к папке":"Путь к программе или ярлыку";
        detail.Text=k==0?"Выберите файл .exe или ярлык .lnk на компьютере.":k==1?"Откроется в Проводнике.":k==2?"Укажите полный адрес, включая https://. Сайт откроется на компьютере.":k==16?"Эта позиция останется пустой.":"Действие выполняется на подключённом компьютере.";
        PaintButtons();loading=false;
    }
    void Pick(){
        string picked="";
        if(Current.Kind=="exe"){
            using(var f=new OpenFileDialog{Filter="Программы и ярлыки|*.exe;*.lnk",DereferenceLinks=false,CheckFileExists=true,RestoreDirectory=true}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;picked=f.FileName;
            }
        }else{
            using(var f=new FolderBrowserDialog{ShowNewFolderButton=false}){
                if(f.ShowDialog(this)!=DialogResult.OK)return;picked=f.SelectedPath;
            }
        }
        path.Text=picked;
        string n=Current.Kind=="exe"?Path.GetFileNameWithoutExtension(picked):new DirectoryInfo(picked).Name;
        name.Text=n.Substring(0,Math.Min(22,n.Length));
    }
    void Commit(){
        for(int p=0;p<2;p++)for(int i=0;i<9;i++){
            string err=DeckConfig.Problem(data.Profiles[p][i],p==data.Active);
            if(err!=null){data.Active=p;pos=i;ShowTile();MessageBox.Show(this,err,"TaktDex");return;}
        }
        try{apply(data);Close();}catch(Exception e){MessageBox.Show(this,e.Message,"TaktDex");}
    }
}
