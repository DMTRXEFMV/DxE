const assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs');
const text=fs.readFileSync(require.resolve('../app/panel.html'),'utf8');
const sandbox={location:{hash:''},history:{replaceState(){}},sessionStorage:{},window:{addEventListener(){}},
 document:{hidden:true,addEventListener(){},querySelector(){return null}},setInterval(){},clearInterval(){},clearTimeout(){}};
const run=code=>vm.runInNewContext(code,sandbox,{timeout:1000});
run(text.match(/<script>([\s\S]+?)<\/script>/)[1]);
assert.equal(run('themes216.length'),6);
assert.equal(run('Object.values(cmd216).every(a=>a[1].split("|").length===8&&a[2].split("|").length===8)'),true);
assert.equal(run("source216('https://example.org/')"),'link');
assert.equal(run("source216('function test(){}')"),'code');
assert.equal(run("source216('sample note')"),'text');
assert.ok(run("ops216.includes('xdraft')&&ops216.includes('xswitch')"));
run('d={tools:{}};info={mic:{mute:true,level:25},sound:{level:88},shots:2}');
assert.equal(run('ribbonBody().match(/<button/g).length'),14);
assert.ok(run('ribbonBody().includes("Микрофон")&&ribbonBody().includes("Снимки")'));
assert.equal(run('d.tools.ribbon=Object.keys(toolCommands).slice(0,12);ribbonBody().includes("--slots:6")'),true);
assert.equal(run('queueChats([{phase:"done",unread:true},{phase:"ask"},{phase:"err"},{phase:"run",pinned:true},{phase:"run"}].map(t=>({...t,canOpen:true}))).map(t=>t.phase).join()'),'ask,err,done,run');
assert.equal(run('queueChats([{phase:"ask",canOpen:false}]).length'),0);
console.log("OK ribbon, 12 buttons, local Codex queue");
assert.equal(run('mixerOf([{name:"msedge",value:42}],{app:"Edge"}).value'),42);
assert.equal(run('mixerOf([{name:"chrome",value:-1}],{app:"Chrome"})'),null);
assert.equal(run('mixerOf([{name:"chrome",value:40},{name:"Chrome",value:70}],{app:"Chrome"})'),null);
run('dockData={id:"p",app:"Spotify",title:"<img>",length:110,pos:5,playing:true,toggle:true};dockCovers.p="data:image/jpeg;base64,ok"');
assert.ok(run('playerStrip(true).includes("&lt;img&gt;")&&playerStrip(true).includes("base64,ok")&&playerStrip(true).includes("ПК")'));
assert.ok(run('d.tools.volume=d.tools.covers=false;!playerStrip(true).includes("base64,ok")&&!playerStrip(true).includes("tvolume")'));
console.log("OK player preferences, application mixer fallback and escaping");
assert.equal(run('libSelection.add("b").add("a");previewSelection().join()'),'b,a');
assert.ok(run('library={canPaste:false};!textPage(false,[{text:"<script>",time:"10:00",id:"x"}]).includes("<script>")'));
assert.ok(run('d.tools.flags=Array(7).fill(false);toolBadges().length===0'));
console.log("OK selection order, escaped clipboard and optional indicators");

// The phone sees one entry per openable thread, even when it is on multiple pages.
run('ai={tasks:[{key:"one",canOpen:true}],tracker:[{key:"one",canOpen:true},{key:"two",canOpen:true},{key:"hidden"}],spaces:[{key:"three",canOpen:true}]}');
assert.equal(run('tdList().map(t=>t.key).join()'),'one,two,three');
assert.equal(run('tdSelect="three";tdCurrent().key'),'three');
assert.equal(run('tdSelect="removed";tdCurrent().key'),'one');
assert.equal(run('tdOptions().blocks.join()'),'clock,device,limits,tasks,apps');
assert.equal(run('tdCountdown()'),'25:00');
assert.equal(run('info.focus={mode:"pause",left:77};tdCountdown()'),'01:17');
assert.equal(run('tdPct({used:300,capacity:250})'),100);
assert.equal(run('tdPct({used:0,capacity:0})'),null);
console.log("OK Codex spaces, section defaults and focus countdown");

// Stale CPU or Android samples must never masquerade as current measurements.
run('online=false;window.tdDevice(724,1777,90,351,17,false,false,0,60,0);tdCpu=18;tdCpuStamp=Date.now()');
assert.equal(run('tdCpuValue()'),null);
assert.equal(run('online=true;tdCpuValue()'),18);
assert.ok(run('tdHealth().includes("724 МиБ")&&tdHealth().includes("35,1 °C")&&tdHealth().includes("1,7%")'));
assert.equal(run('tdCpuStamp-=11000;tdCpuValue()'),null);
assert.equal(run('tdReading.time-=12000;tdFresh()'),null);
assert.ok(run('tdHealth().includes("Нет свежих данных")&&!tdHealth().includes("724 МиБ")'));
console.log("OK health data, offline state and sample expiry");
