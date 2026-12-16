// Run the actual panel script with the polling loop disabled. No device or network.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const panel = fs.readFileSync(require.resolve('../app/panel.html'), 'utf8');
const script = panel.match(/<script>([\s\S]+?)<\/script>/)[1];
const sandbox = {
  window: { addEventListener() {} }, document: { hidden: true, addEventListener() {} },
  location: { hash: '' }, sessionStorage: {}, history: { replaceState() {} }, setInterval() {}
};
vm.runInNewContext(script, sandbox, { timeout: 1000 });
const frame = (...args) => Object.values(sandbox.frameFor(...args));
assert.deepEqual(frame(1600,720,1920,1080,false),['side',320,0,1280,720]);
assert.deepEqual(frame(1600,720,1920,1080,true),['center',160,0,1280,720]);
assert.deepEqual(frame(1280,800,1920,1080,false),['top',0,80,1280,720]);
assert.deepEqual(frame(1280,800,1920,1080,true),['center',0,40,1280,720]);
assert.deepEqual(frame(1024,768,1920,1080,false),['top',0,192,1024,576]);
assert.deepEqual(frame(1024,768,1920,1080,true),['center',0,96,1024,576]);
assert.deepEqual(frame(1600,720,360,640,true),['center',597.5,0,405,720]);
assert.deepEqual(frame(1280,720,1280,720,false),['center',0,0,1280,720]);
assert.deepEqual(frame(1600,720,0,0,false),['center',0,0,1600,720]);
assert.equal(sandbox.sceneVariant(1600,720),'wide');
assert.equal(sandbox.sceneVariant(1920,1200),'pad');
assert.equal(sandbox.sceneVariant(1280,800),'mini');
vm.runInNewContext("d={scene:0,art:{night:2,idle:5}};g={active:-1,media:[{scene:6,label:'Personal'}]};touchedAt=0",sandbox);
assert.equal(sandbox.canIdle({idleFor:300},300000),true);
assert.equal(sandbox.canIdle({idleFor:299},300000),false);
assert.equal(sandbox.canIdle({idleFor:600},10000),false);
assert.equal(sandbox.nightChoice(22),2);
assert.equal(sandbox.nightChoice(7),-1);
assert.equal(sandbox.available(3),false);
assert.equal(sandbox.available(6),true);
console.log('OK automatic docks, centering, screen profiles, idle delay and night schedule');
for(const [w,h] of [[640,360],[1920,1080],[3840,2160]])assert.equal(frame(1600,720,w,h,false)[1],320);
for(const [w,h] of [[768,360],[800,360],[1599,720]])assert.equal(frame(1600,720,w,h,false)[0],'center');
assert.deepEqual(frame(1600,720,1000,360,false),['top',0,144,1600,576]);
assert.equal(frame(0,0,640,360,false)[0],'center');
console.log('OK video aspect ratios, resolution changes, rounding and missing metadata');

// Loading can emit an error event before Android WebView has a MediaError.
const status = { hidden:true, insertAdjacentHTML() {} };
const retry = [];
let video;
const media = { append(v){ video=v; } };
sandbox.document = {
  hidden:false,
  createElement(){ return { play:async()=>{}, pause(){}, removeAttribute(){}, load(){}, remove(){} }; },
  getElementById(id){ return id==='media'?media:status; }
};
sandbox.clearTimeout = ()=>{};
sandbox.setTimeout = (cb,delay)=>{ if(delay<35000)retry.push(cb); };
sandbox.media = media;
(async()=>{
  await vm.runInNewContext("api=async()=> 'a'.repeat(48);g={mediaRev:'media',rev:'game'};d={motion:true};playMovie(media)", sandbox);
  assert.match(video.src,/\/media$/);
  video.onerror();
  assert.equal(retry.length,0);
  video.onplaying();
  assert.equal(status.hidden,true);
  let stops=0,plays=0;
  sandbox.document.querySelector=selector=>selector==='video'?video:null;
  video.pause=()=>{stops++};
  video.play=async()=>{plays++};
  vm.runInNewContext("online=true;info={power:{hot:false}};window.dxeThermal(true)",sandbox);
  assert.equal(stops,1);
  assert.match(status.textContent,/Пауза/);
  vm.runInNewContext("info.power.hot=true;window.dxeThermal(false)",sandbox);
  assert.equal(plays,0);
  vm.runInNewContext("info.power.hot=false;checkHeat()",sandbox);
  assert.equal(plays,1);
  console.log('OK native overheat pause, held until both temperature sources cool');
  video.error={code:2};
  video.onerror();
  assert.equal(retry.length,1);
  assert.match(status.textContent,/Повторное подключение/);
  console.log('OK video startup, media revision and automatic retry');
})().catch(err=>{console.error(err);process.exitCode=1;});
