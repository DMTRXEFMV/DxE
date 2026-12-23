// Static fixture injected into offline previews. It never talks to ADB or the local host.
const sample = {
  mic:{level:83,mute:false,peak:32},shots:8,
  actions:{nonce:'preview',program:'codex',scope:'codex',ready:true,playing:true,capture:false},sound:{level:43,mute:false},
  build, host: 'STUDIO-PC', cpu: 18, ram: 46, page: 'DEMO_PAGE-preview',
  deck: {
    awaySettings:{pc:true,wait:0,mode:1,source:[5,1],names:['Фотографии Windows','Ночной дождь','Над Землёй','Перевал','Расплав','Горизонт · чёрная дыра','Своё фото или видео','Папка фотографий','Тёмный фон','Как на телефоне'],modes:['Дублировать','Расширить','Разные заставки','Только основной','Только второй'],delays:[0,5,15,30,60,120,300]},
    instruments:{Sync:true,Away:true,Pause:true,Delay:30,Dim:35,Scene:1,Stamp:'demo',Game:0,Start:[0,5,8],Pages:'0123 0145 0641 7:01 5891 0127 4560 0231 0123 0456 7823'.split(' ').map(s=>({Slots:[...s].map(x=>x.charCodeAt(0)-48),Layout:2,ConvertUnits:[],Warn:[]})),Visits:['Лира','Астра','Вега','Мира','Эос'],Notes:[],Inventory:[0,0,2,4,300,180,69,840]},
    tools:{flags:[true,true,true,true,true,true,true],history:true,shots:true,covers:true,volume:true,
      phrases:['Продолжить','Согласовать','Только план','Обновить документацию'].map((label,i)=>({label,group:i===3?'Выпуск':'Работа'}))},
    collect:true,profile:'STUDIO-PC',workdays:31,routine:{Do:['off','off','off','off','off','summary','off'],Delay:[0,0,0,0,0,0,0],If:[0,0,0,0,0,0,0],Low:10,Night:22},
    active: 0, rev: 'demo', labels: true, arrows: true, accent: 3, font: 0, clock: 0,
    scene: 1, art:{glance:true,rate:0}, favorites:[{kind:"prev",name:"Назад"},{kind:"play",name:"Пуск / пауза"},{kind:"next",name:"Далее"}], gpu:true, quiet:true, motion: true, night: false, fps: true, alerts: true, check: true, pinned: true,
    tiles: [
      ['Codex','codex'], ['VS Code','exe'], ['Chrome','exe'],
      ['Проводник','files'], ['GitHub','url','github.com'], ['Telegram','telegram'],
      ['Notion','url','notion.so'], ['Figma','url','figma.com'], ['YouTube','url','youtube.com']
    ].map(([name,kind,site])=>({name,kind,site:site||''}))
  },
  game: {
    active: 0, count: 1, rev: 'game', keys: ['F1','F2','F3','F4','F5','F6'],
    labels: ['Карта','Инвентарь','Задания','Камера','Гараж','Меню'],
    name: 'Автосимулятор', mb: 6150, seconds: 737, fps: 96
  }
};
const sampleIcons = DEMO_ICONS, demoArt=DEMO_ART, demoMotion=DEMO_MOTION;
if(!demoMotion)sample.deck.motion=false;
sample.deck.desk={blocks:['clock','device','limits','tasks','apps'],reverse:false,silent:true,minutes:25,allowed:[1,2,3,4,5,6,7,8]};
sample.focus={mode:'idle',left:0,quiet:false};
const demoLinks={one:[1,4,3],two:[7,2],three:[4,1],four:[6,4],five:[2,3],six:[8]};
let demoEnd=0;
function demoPhone(){window.tdDevice(516,1850,87,325,124,true,false,0,60,0)}
demoPhone();setInterval(demoPhone,3000);
if(sample.page==='deck-preview')sample.game.row={id:'demo',buttons:[{name:'Назад',kind:'keys',hint:'Alt+Left'},{name:'Вернуть вкладку',kind:'keys',hint:'Ctrl+Shift+T'},{name:'Найти',kind:'keys',hint:'Ctrl+F'}]};
if(demoMotion&&sample.page==='art-preview'){
 const slugs=['','neon','relay','','leo','foundry'];
 sample.game.media=[{scene:3,video:true,id:'demo1',label:'Видео 16∶9'},{scene:6,video:false,id:'demo2',label:'Фото 4∶3'}];
 sample.deck.art={fill:0,start:1};
 sample.game.active=-1;
 window.gallery={
  select(id){if(page!=='art')change('art');chooseScene(id);render()},
  clock(){document.querySelector('[data-a="hide"]')?.click()},
  fill(i){sample.deck.art.fill=i;layoutAmbient()},
  current(){return page==='art'?scene:-1},
  file(i,url,video){
    const value=sample.game.media[i];
    value.label='Свой '+(i+1);value.url=url;value.video=video;
    this.select(value.scene)
  }
 };
 const show=media;
 media=async function(){
  const item=files().find(x=>x.scene===scene);
  if(!own(scene))return show();
  const el=$('media'),m=document.createElement(item.video?'video':'img');
  m.onloadedmetadata=m.onload=layoutAmbient;m.muted=m.loop=m.playsInline=true;
  m.src=item.url||(scene===3?'demo.mp4':'demo.png');
  el.append(m);if(item.video)m.play().catch(()=>{})
 };
 playBuiltIn=async function(el,variant){
  const v=document.createElement('video');v.muted=v.loop=v.playsInline=true;
  v.src=slugs[scene]+'-'+variant+'.mp4';el.append(v);v.play().catch(()=>{})
 }
}
api = async (path, method='GET') => {
  if(path==='device-cpu')return '51';
  if(path.startsWith('tool/demo/space/')){
    const parts=path.split('/'),key=parts[3],cmd=parts[4];
    if(cmd==='open')return 'demo';
    if(cmd.startsWith('bind'))demoLinks[key]=Array.from(cmd.slice(4),Number);
    return 'ok'
  }
  if(path.startsWith('tool/demo/focus/')){
    const f=sample.focus,op=path.split('/')[3];
    if(op==='reset')Object.assign(f,{mode:'idle',left:0,quiet:false});
    if(op==='pause')Object.assign(f,{mode:'pause',quiet:false});
    if(op==='start'){demoEnd=Date.now()+1000*(f.mode==='pause'?f.left:sample.deck.desk.minutes*60);f.mode='run';f.quiet=sample.deck.desk.silent}
    return 'ok'
  }
  if(path.startsWith('day/')){
    const at=Math.floor(Date.now()/1000);
    const events=['Импорт товаров','Тесты API','Дизайн витрины','Расчёт доставки','TaktDex · Панель','Документация'].map((name,i)=>({
      key:['five','three','two','ship','one','four'][i],name,phase:['ask','err','done','done','run','run'][i],at:at-(i+1)*82,id:10-i,signal:0
    }));
    return JSON.stringify({at,session:'demo',serial:11,events,names:events,running:3,asking:1,remaining:52,
      summary:{id:11,at:at-300,duration:864,spent:1.4,done:2,ask:1,errors:1,unread:2,keys:events.slice(0,4).map(x=>x.key)}})
  }
  if(path.startsWith('days/')){
    const period=Number(path.slice(5)),n=period===1?1:period===7?5:21;
    const history=Array.from({length:period},(_,i)=>({date:new Date(2026,11,i+1).toISOString().slice(0,10),spent:[12,8,17,11,15,2,4][i%7],peak:301+(i*19)%54}));
    return JSON.stringify({period,history,totals:{starts:12*n,done:9*n,errors:n,seconds:6432*n,timed:8*n,parallel:4,
      hours:[0,0,0,0,0,0,1,2,7,9,16,19,10,5,15,12,22,17,13,6,3,7,5,0],active:125*n,shots:17*n,windows:24*n,
      modes:[2300,3540,0,1770,744,12040].map(v=>v*n),tiles:[28,11,7,3,0,14,0,2,1],buttons:[66,34,11,9,8,0,5,3,8,4],
      hands:[13,17,33,8].map(v=>v*n),latency:[8008,14960,22638,5408].map(v=>v*n),wrong:0,reasons:[0,3,1,0,2,0,0,0,1],
      connected:20394*n,camera:4783*n,video:1144*n,loss:1,boot:2610,bootSamples:2,peak:348,charge:83,limited:65,returns:4*n}});
  }
  if(path.startsWith('action/')){
    const cmd=path.split('/').pop();
    if(cmd==='quick1')return 'players';
    sample.actions.capture=cmd==='quick0'||cmd==='timer';
    return sample.actions.capture?'shot':'ok'
  }
  if(path.startsWith('playback/'))return 'ok';
  if(path.startsWith('tool/demo/')){
    const [kind,ticket,cmd,id]=path.slice(10).split('/');
    if(kind==='diagnosis')return JSON.stringify({version:'2.17.1',connected:true,native:true,channel:'Учебный сеанс · USB подключён',away:'На месте',history:true,shots:true});
    if(kind==='inputs')return JSON.stringify([{key:'mic1',active:true,name:'Микрофон Windows'},{key:'mic2',active:false,name:'USB Audio'}]);
    if(kind==='outputs')return JSON.stringify(['Динамики · Realtek Audio','Наушники · USB','Монитор · HDMI'].map((name,i)=>({name,key:'audio'+i,active:i===0,volume:{level:[43,22,70][i]}})));
    if(['draft','program','output','reconnect','presence'].includes(kind))return 'demo';
    if(kind==='mic'||kind==='sound'){
      if(ticket==='mute'||ticket==='unmute')sample[kind].mute=ticket==='mute';
      else sample[kind].level=+ticket;
      return JSON.stringify(sample[kind])
    }
    const art=Object.values(demoArt).filter(Boolean);
    if(cmd==='preview')return art[Number(id)%art.length]||'';
    if(cmd)return 'ok';
    const entries=kind==='shots'?Array.from({length:8},(_,i)=>({id:String(i),time:'16:'+pad(24-i*3),pin:i===0,thumb:art[i%art.length]||sampleIcons[0],width:1600,height:720})):
      ['Проверь результат и подведи итоги.','https://github.com/DMTRXEFMV/TaktDex','const panel = { mode: "focus", minutes: 25 };','Проверить сборку для Windows и Android','https://dmtrxefmv.github.io/'].map((text,i)=>({id:'demo'+i,text,time:'16:'+pad(23-i*4),pin:i===0}));
    return JSON.stringify({entries,ticket:'demo',canPaste:true,count:entries.length});
  }
  if(path==='players')return JSON.stringify({covers:{m1:Object.values(demoArt).filter(Boolean)[0]},items:[
    {id:'m1',app:'Яндекс Музыка',title:'Огни города',artist:'Ночная смена',playing:true,prev:true,next:true,toggle:true,seek:true,length:259,pos:108},
    {id:'m2',app:'Chrome',title:'YouTube · Горы с высоты',artist:'Видео',playing:false,prev:false,next:true,toggle:true,seek:true,length:602,pos:7}
  ]});
  if(path==='recent')return JSON.stringify({items:['1С','Проводник','1С'].map((name,i)=>({name,key:'w'+i,index:i+1,
    title:['Торговля · Учебная база','Материалы проекта','Бухгалтерия · Демобаза'][i],icon:i===1?sampleIcons[3]:null}))});
  if(path==='quiet')return 'new';
  if(path==='glance')return JSON.stringify({run:3,ask:1});
  if(path.startsWith('gpu/'))return JSON.stringify({value:62,values:Array.from({length:60},(_,i)=>Math.round(53+12*Math.sin(i/5)+7*Math.cos(i/1.76)+5*Math.cos(i*1.52)))});
  if(path==='mixer')return JSON.stringify({ok:true,items:['DemoGame','Discord','Spotify','Chrome'].map((name,i)=>({id:String(i),name,value:[76,85,32,55][i],active:i!==3,mute:i===3,pinned:i<2}))});
  if (method !== 'GET') {
    if(path.startsWith('thread/')||path.startsWith('tracker/'))return 'demo';
    toast('Демонстрация · команды на ПК отключены');
    return 'ok';
  }
  const now=new Date(), ts=Math.floor(now.getTime()/1000);
  if(path.startsWith('poster/'))return demoArt[path.split('/')[1]]||'';
  if (path === 'state') {
    const f=sample.focus;
    if(f.mode==='run'){
      f.left=Math.max(0,Math.ceil((demoEnd-Date.now())/1000));
      if(!f.left){f.mode='done';f.quiet=false}
    }
    sample.time=pad(now.getHours())+':'+pad(now.getMinutes());
    return JSON.stringify(sample);
  }
  if (path === 'icons/demo') return JSON.stringify(sampleIcons);
  if (path === 'analytics') {
    const rows=['TaktDex · Сенсорная панель','Дизайн магазина','Новый сайт','Переезд проекта','Документация API','Тесты приложения','Настройка среды']
      .map((name,i)=>({name,key:'c'+i,tokens:[2841650,1550228,720920,486020,308930,201428,85654][i],busy:i===0}));
    return JSON.stringify({rows,total:rows.reduce((n,x)=>n+x.tokens,0),count:rows.length,at:ts-12})
  }
  if (path === 'codex') return JSON.stringify({
    tasks:[
      {key:'one',busy:true,name:'TaktDex · Панель',pinned:true,time:ts-41,used:160000,capacity:250000},
      {key:'two',busy:false,unread:true,name:'Дизайн витрины',pinned:true,time:ts-12,used:47500,capacity:250000},
      {key:'three',busy:false,phase:'err',name:'Тесты API',pinned:true,time:ts-146,used:210000,capacity:250000},
      {key:'four',busy:true,name:'Документация',pinned:false,time:ts-82,used:77500,capacity:250000},
      {key:'five',busy:false,phase:'ask',name:'Импорт товаров',time:ts-92,used:122500,capacity:250000},
      {key:'six',busy:true,name:'Заставка',time:ts-63,used:67500,capacity:250000}
    ].map((t,i)=>({...t,links:demoLinks[t.key]||[],slot:t.pinned?i:-1,since:ts-[480,12,146,340,185,72][i],phase:t.phase||(t.busy?'run':'done'),canOpen:true})),
    tracker:[
      ['five','Импорт товаров','ask',3,49],['three','Тесты API','err',9,84],
      ['two','Дизайн витрины','done',1,19],['ship','Расчёт доставки','done',7,82],
      ['one','TaktDex · Панель','run',0,64],['four','Документация','run',4,31],
      ['six','Заставка','run',11,27],['shop','Карточка товара','done',19,74],
      ['move','Переезд ноутбука','stop',28,16],['report','Обзор за неделю','done',46,33]
    ].map(([key,name,phase,min,pct],i)=>({key,name,phase,links:demoLinks[key]||[],at:ts-min*60,time:ts-min*60-8,
      since:ts-[185,88,89,150,480,306,96,603,42,363][i],busy:phase==='run',unread:i===2||i===3,pinned:['one','two','three'].includes(key),
      mark:[3,1,0,2,4,0,1,0,0,0][i],used:pct*2500,capacity:250000,canOpen:true})).sort((a,b)=>b.at-a.at),
    forecast:{average:14,balance:18,days:[12,16,6,null,null,null,null].map((spent,i)=>({date:'2026-12-'+(14+i),work:i<5,spent}))},
    auto:true,limitsAt:ts-12,showPace:true,pace:{plan:20,spent:6,work:true,measuredToday:true},checkedAt:ts,
    first:{minutes:300,used:27,reset:ts+6480},
    second:{minutes:10080,used:48,reset:ts+486000}
  });
  throw Error('Unknown preview endpoint');
};
