// Static fixture injected into offline previews. It never talks to ADB or the local host.
const sample = {
  actions:{nonce:'preview',ready:true,playing:true,capture:false},sound:{level:43,mute:false},
  build, host: 'STUDIO-PC', cpu: 18, ram: 46, page: 'DEMO_PAGE-preview',
  deck: {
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
  if(path.startsWith('action/')){
    const cmd=path.split('/').pop();
    if(cmd==='quick1')return 'players';
    sample.actions.capture=cmd==='quick0'||cmd==='timer';
    return sample.actions.capture?'shot':'ok'
  }
  if(path.startsWith('playback/'))return 'ok';
  if(path==='players')return JSON.stringify({items:[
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
    sample.time=pad(now.getHours())+':'+pad(now.getMinutes());
    return JSON.stringify(sample);
  }
  if (path === 'icons/demo') return JSON.stringify(sampleIcons);
  if (path === 'analytics') {
    const rows=['D×E · Сенсорная панель','Дизайн магазина','Новый сайт','Переезд проекта','Документация API','Тесты приложения','Настройка среды']
      .map((name,i)=>({name,key:'c'+i,tokens:[2841650,1550228,720920,486020,308930,201428,85654][i],busy:i===0}));
    return JSON.stringify({rows,total:rows.reduce((n,x)=>n+x.tokens,0),count:rows.length,at:ts-12})
  }
  if (path === 'codex') return JSON.stringify({
    tasks:[
      {key:'one',busy:true,name:'D×E · Панель',pinned:true,time:ts-41,used:160000,capacity:250000},
      {key:'two',busy:false,unread:true,name:'Дизайн витрины',pinned:true,time:ts-12,used:47500,capacity:250000},
      {key:'three',busy:false,phase:'err',name:'Тесты API',pinned:true,time:ts-146,used:210000,capacity:250000},
      {key:'four',busy:true,name:'Документация',pinned:false,time:ts-82,used:77500,capacity:250000},
      {key:'five',busy:false,phase:'ask',name:'Импорт товаров',time:ts-92,used:122500,capacity:250000},
      {key:'six',busy:true,name:'Заставка',time:ts-63,used:67500,capacity:250000}
    ].map((t,i)=>({...t,slot:t.pinned?i:-1,since:ts-[480,12,146,340,185,72][i],phase:t.phase||(t.busy?'run':'done'),canOpen:true})),
    tracker:[
      ['five','Импорт товаров','ask',3,49],['three','Тесты API','err',9,84],
      ['two','Дизайн витрины','done',1,19],['ship','Расчёт доставки','done',7,82],
      ['one','D×E · Панель','run',0,64],['four','Документация','run',4,31],
      ['six','Заставка','run',11,27],['shop','Карточка товара','done',19,74],
      ['move','Переезд ноутбука','stop',28,16],['report','Обзор за неделю','done',46,33]
    ].map(([key,name,phase,min,pct],i)=>({key,name,phase,at:ts-min*60,time:ts-min*60-8,
      since:ts-[185,88,89,150,480,306,96,603,42,363][i],busy:phase==='run',unread:i===2||i===3,pinned:['one','two','three'].includes(key),
      used:pct*2500,capacity:250000,canOpen:true})).sort((a,b)=>b.at-a.at),
    auto:true,limitsAt:ts-12,showPace:true,pace:{plan:20,spent:6,work:true,measuredToday:true},checkedAt:ts,
    first:{minutes:300,used:27,reset:ts+6480},
    second:{minutes:10080,used:48,reset:ts+486000}
  });
  throw Error('Unknown preview endpoint');
};
