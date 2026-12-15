// Static fixture injected into offline previews. It never talks to ADB or the local host.
const sample = {
  build, host: 'STUDIO-PC', cpu: 18, ram: 46, page: 'DEMO_PAGE-preview',
  deck: {
    active: 0, rev: 'demo', labels: true, arrows: true, accent: 3, font: 0, clock: 0,
    scene: 0, motion: true, night: false, fps: true, alerts: true, check: true, pinned: true,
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
const sampleIcons = DEMO_ICONS;
api = async (path, method='GET') => {
  if (method !== 'GET') {
    if(path.startsWith('thread/'))return 'demo';
    toast('Демонстрация · команды на ПК отключены');
    return 'ok';
  }
  const now=new Date(), ts=Math.floor(now.getTime()/1000);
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
      {key:'two',busy:false,unread:true,name:'Сайт',pinned:true,time:ts-12,used:47500,capacity:250000},
      {key:'three',busy:false,name:'Тесты API',pinned:true,time:ts-146,used:210000,capacity:250000},
      {key:'four',busy:true,name:'Документация',pinned:false,time:ts-82,used:77500,capacity:250000}
    ].map(t=>({...t,canOpen:true})),auto:true,limitsAt:ts-12,showPace:true,pace:{plan:20,spent:6,work:true,measuredToday:true},checkedAt:ts,
    first:{minutes:300,used:27,reset:ts+6480},
    second:{minutes:10080,used:48,reset:ts+486000}
  });
  throw Error('Unknown preview endpoint');
};
