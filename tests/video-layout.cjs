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
const space = sandbox.videoSpace;
for (const [w, h] of [[640,360], [1920,1080], [3840,2160]]) {
  assert.equal(space(1600,720,w,h), 320);
}
assert.equal(space(1600,720,360,640), 1195);
assert.equal(space(1600,720,768,360), 64);
assert.equal(space(1600,720,800,360), 0);
assert.equal(space(1600,720,1000,360), 0);
assert.equal(space(1280,720,1920,1080), 0);
assert.equal(space(1600,720,1599,720), 0);
assert.equal(space(1600,720,0,0), 0);
assert.equal(space(0,0,640,360), 0);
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
