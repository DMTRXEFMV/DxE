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
    toast('Демонстрация · команды на ПК отключены');
    return 'ok';
  }
  const now=new Date(), ts=Math.floor(now.getTime()/1000);
  if (path === 'state') {
    sample.time=pad(now.getHours())+':'+pad(now.getMinutes());
    return JSON.stringify(sample);
  }
  if (path === 'icons/demo') return JSON.stringify(sampleIcons);
  if (path === 'codex') return JSON.stringify({
    tasks:[
      {key:'one',name:'D×E · Панель',pinned:true,time:ts-41,used:160000,capacity:250000},
      {key:'two',name:'Сайт',pinned:true,time:ts-12,used:47500,capacity:250000},
      {key:'three',name:'Тесты API',pinned:true,time:ts-146,used:210000,capacity:250000},
      {key:'four',name:'Документация',pinned:false,time:ts-82,used:77500,capacity:250000}
    ],auto:true,limitsAt:ts-12,
    first:{minutes:300,used:27,reset:ts+6480},
    second:{minutes:10080,used:44,reset:ts+302400}
  });
  throw Error('Unknown preview endpoint');
};
