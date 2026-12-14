// Static sample data for screenshots. No connection to a phone or session logs.
const demo = {
  build, host: 'DEMO', time: '13:27', cpu: 12, ram: 33, page: 'DEMO_PAGE-preview',
  deck: {
    active: 0, profile: 'Рабочий ноут', rev: 'demo',
    tiles: ['files','docs','note','calc','tasks','play','down','mute','up'].map((kind,i)=>({
      kind, name: ['Проводник','Документы','Блокнот','Калькулятор','Диспетчер задач','Пуск / пауза','Тише','Без звука','Громче'][i]
    }))
  },
  game: {
    active: 0, count: 1, rev: 'demo', keys: ['F1','F2','F3','F4','F5','F6'],
    labels: ['Карта','Инвентарь','Задания','Камера','Гараж','Меню'],
    name: 'Демо · игра', mb: 6150, seconds: 737
  }
};
const observed = new Date(2026, 8, 15, 13, 27).getTime() / 1000;
const usage = {time: observed, used: 125000, capacity: 250000, limitsAt: observed,
  first: {used: 28, minutes: 10080, reset: new Date(2038, 8, 20, 12, 0).getTime()/1000}};
api = async path => JSON.stringify(path === 'codex' ? usage : demo);
