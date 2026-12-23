// Run the WebView code in isolation. No camera, device or network.
const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm')
const js=fs.readFileSync(require.resolve('../app/panel.html'),'utf8').match(/<script>([\s\S]+?)<\/script>/)[1]
const calls=[],store=new Map()
const context=vm.createContext({
 window:{addEventListener(){}},location:{hash:''},sessionStorage:{},history:{replaceState(){}},
 document:{hidden:true,addEventListener(){},getElementById(){}},setInterval(){},
 localStorage:{getItem:k=>store.get(k),setItem:(k,v)=>store.set(k,v)},calls
})
const run=code=>vm.runInContext(code,context,{timeout:1600})
run(js)
;(async()=>{
 run(`d={rev:'x',profile:'a',active:0,instruments:{Sync:true,Away:true,Pause:true,Stamp:'one',Scene:4,Dim:45,Delay:30,Start:[0],Game:0},
  awaySettings:{pc:true,mode:1,wait:0,source:[5,1]}};
 g={media:[]};online=true;api=async p=>{calls.push(p);return 'ok'};toast=()=>{};sync217()`)
 assert.equal(run('hc.scene'),4)
 run("actMode='hands';actRev=d.rev;beginAway();awayEdit.mode=2;awayEdit.source[1]=3;hc.delay=60")
 assert.equal(run('d.awaySettings.source[1]'),1)
 assert.equal(await run('commitHand()'),true)
 assert.equal(calls.at(-1),'tool/x/away/1/1/60/45/4/1/0/2/5/3')
 const saved=run('localStorage.getItem(handKey())')
 run("api=async p=>'editor';hc.delay=90")
 assert.equal(await run('commitHand()'),false)
 assert.equal(run('localStorage.getItem(handKey())'),saved)
 run("d.instruments.Sync=false;api=async()=>{throw Error('USB write while disabled')}")
 assert.equal(await run('commitHand()'),true)
 run("actMode='';d.instruments.Sync=true;d.rev='y';api=async p=>{calls.push(p);return 'ok'};sync217()")
 assert.equal(run('hc.delay'),90,'a new revision with identical stamp must keep a local choice')
 run("d.instruments.Stamp='two';d.instruments.Delay=15;sync217()")
 assert.equal(run('hc.delay'),15)
 run("awayScene=6;window.tdPresence(25,2,18)")
 assert.equal(calls.at(-1),'tool/y/presence/25/2/18/6','report scene actually shown')
 console.log('OK Away settings, two displays, conflicts, local mode, profile stamp and active scene')
})().catch(err=>{console.error(err);process.exitCode=1})
