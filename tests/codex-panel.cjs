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

run('online=true; d.showTitles=true;');
assert.match(view({tasks:tasks.map((t,i)=>({...t,busy:i===0}))}), /Работает/);
assert.match(run('stats()'),/Ожидает/);
assert.match(run('activity({busy:null})'),/Нет данных/);
const rows=tasks.concat([{key:'five',name:'Пятый'},{key:'six',name:'Шестой'}]).map(t=>({...t,tokens:100}));
run('usage='+JSON.stringify({rows,total:600,count:6,at:0})+';');
const chart=run('rankings()');
assert.equal((chart.match(/class="leader entry"/g)||[]).length,5);
assert.doesNotMatch(chart,/Шестой|<b>Мой проект<\/b>/);
assert.match(chart,/16,67%/);
assert.match(run("offset=5;rankings()"),/Шестой/);
assert.match(run("picked='six';rankings()"),/100 из 600/);
assert.doesNotMatch(run('online=false;rankings()'),/Шестой|Токены/);
console.log('OK status badges, top five of all local chats, paging and details');

run('online=true');
const tickAt=1800000000;
const fixture=(used=48,elapsed=2)=>({tasks,first:hours,second:{minutes:10080,used,reset:tickAt+350000},
  pace:{total:5,elapsed},showPace:true,limitsAt:tickAt,checkedAt:tickAt});
assert.match(view(fixture()),/Темп 24%\/день.*План 20%.*\+4 п. п\./);
assert.match(view(fixture(40)),/По плану/);
assert.match(view(fixture(32)),/−4 п. п\./);
assert.match(view(fixture(0)),/Темп 0%/);
assert.match(view(fixture(6,.5)),/Расход 6%.*План 10%.*К этому часу/);
assert.match(view(fixture(12,0)),/План 0%/);
assert.match(view(fixture(91,5)),/Смен больше нет/);
assert.match(view({...fixture(),checkedAt:tickAt+601}),/Замер устарел/);
assert.doesNotMatch(view({...fixture(),checkedAt:tickAt+350001}),/Темп 24%|52%/);
assert.doesNotMatch(view({...fixture(),second:null}),/Темп/);
assert.doesNotMatch(view({...fixture(),showPace:false}),/Темп/);
assert.match(view({...fixture(),first:null}),/Темп 24%/);
assert.match(view({...fixture(),second:{...week}}),/Темп —/);
run('paceDetails=true');
assert.match(view(fixture()),/17,3%/);
assert.doesNotMatch(view(fixture(50,5)),/Infinity|NaN/);
assert.match(view(fixture(94,4.5)),/На остаток смены<\/span><b>6%/);
run("g={active:-1};page='ai';touchedAt=0");
assert.equal(run('shouldDim({enabled:true,idle:true},299999)'),false);
assert.equal(run('shouldDim({enabled:true,idle:true},300000)'),true);
assert.equal(run('shouldDim({enabled:true,idle:false},300000)'),false);
assert.equal(run('g.active=0;shouldDim({enabled:true,idle:true},300000)'),false);
assert.equal(run("g={active:-1,video:true};page='art';scene=3;shouldDim({enabled:true,idle:true},600000)"),false);
assert.equal(run("scene=0;timer=650000;shouldDim({enabled:true,idle:true},600000)"),false);
console.log('OK weekly rates, reset, freshness, partial shifts, independent idle conditions and exceptions');
