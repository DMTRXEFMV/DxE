// Run the shipped UI logic with an isolated clock and no USB connection.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const panel = fs.readFileSync(require.resolve('../app/panel.html'), 'utf8');
const sandbox = {
  window: { addEventListener() {} }, document: { hidden: true, addEventListener() {} },
  location: { hash: '' }, sessionStorage: {}, history: { replaceState() {} }, setInterval() {}
};
const run = code => vm.runInNewContext(code, sandbox, { timeout: 1000 });
run(panel.match(/<script>([\s\S]+?)<\/script>/)[1]);
run('online=true; d={alerts:true,check:true}; checked=Date.now()/1000;');
const tasks = Array.from({length:4}, (_, i) => ({
  key:'t'+i, name:i?'Задача '+i:'<b>Мой проект</b>', time:1700000000+i,
  pinned:i<2, used:i*40, capacity:100
}));
const week={minutes:10080,used:0};
const hours={minutes:300,used:100};
const view = data=>run('ai='+JSON.stringify(data)+';stats()');
const grid=view({tasks,first:week,second:hours});
assert.equal((grid.match(/data-a="task:/g)||[]).length,4);
assert.equal((grid.match(/class="glass quota/g)||[]).length,2);
assert.match(grid,/&lt;b&gt;Мой проект&lt;\/b&gt;/);
assert.match(grid,/critical">80%/);
assert.match(grid,/critical">0%/);
assert.match(grid,/>100%/);
run("expanded='t2'");
const detail=view({tasks:[...tasks].reverse(),first:week});
assert.match(detail,/Все задачи/);
assert.match(detail,/Контекст заполнен на 80%/);
assert.match(detail,/Нет данных о лимите на 5 ч/);
assert.doesNotMatch(detail,/data-a="task:/);
const removed=view({tasks:tasks.slice(0,2)});
assert.equal(run('expanded'),'');
assert.match(removed,/Лимиты пока не получены/);
assert.match(view({tasks:[{key:'offline',name:'Нет данных',time:0}]}),/Нет замера/);
assert.match(view({tasks:[],auto:false}),/Нет закреплённых задач/);
run('online=false');
assert.doesNotMatch(view({tasks,first:week}),/Задача 1|100%|Проверено/);
console.log('OK Codex cards, per-task detail, escaping, quota states, pinned-only and unplugging');
