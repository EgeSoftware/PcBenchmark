const {test} = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const S = require('../../PcBenchmark.Web/wwwroot/js/builder-state.js');
const script = fs.readFileSync(require('node:path').join(__dirname,'../../PcBenchmark.Web/wwwroot/js/builder.js'),'utf8');
class Element {
 constructor(){this.children=[];this.events={};this.dataset={};this.value='';this.hidden=false;this.disabled=false;this.textContent='';}
 addEventListener(k,fn){this.events[k]=fn;}
 append(...items){this.children.push(...items);}
 replaceChildren(){this.children=[];}
 focus(){this.focused=true;}
 select(){this.selected=true;}
 querySelector(s){return s==='button'?this.children.find(x=>x.type==='button'):null;}
}
const result = state => ({state,issues:[],items: Object.keys(S.limits).flatMap(slot=>
 (Array.isArray(state[slot])?state[slot]:state[slot]?[state[slot]]:[]).map(id=>({slot,id,name:`${slot} ${id}`,detailPath:`hardware/${slot}/${slot}-${id}`}))),
 assessment:{status:1,checks:[{key:'BuildCheckSocket',status:0}]},missingSlots:['motherboard','psu','case','cooler']});
const flush = async()=>{await new Promise(r=>setImmediate(r)); await new Promise(r=>setImmediate(r));};
function harness({saved=null, shared=false, addition=false, initialState=S.empty(), blocked=false}={}){
 const ids=Object.fromEntries(['pc-builder','build-initial','build-warning','build-notice','build-count','build-status','build-summary-items','build-missing','build-checks','build-link','build-share','build-reset','build-retry','build-picker','build-picker-title','build-search','build-results','build-search-status'].map(k=>[k,new Element()]));
 ids['pc-builder'].dataset.culture='en';
 const adds=Object.keys(S.limits).map(slot=>Object.assign(new Element(),{dataset:{slot}}));
 const lists=Object.fromEntries(Object.keys(S.limits).map(k=>[k,new Element()]));
 ids['pc-builder'].querySelector=s=> s.startsWith('[data-items')?lists[s.match(/"(\w+)"/)[1]]:adds.find(a=>a.dataset.slot===s.match(/"(\w+)"/)[1]);
 ids['pc-builder'].querySelectorAll=s=>s==='.build-add'?adds:[...adds,ids['build-share'],ids['build-reset'],...Object.values(lists).flatMap(l=>l.children.flatMap(c=>c.children.filter(e=>e.type==='button')))];
 const messages=Object.fromEntries(['BuildInvalidSaved','BuildInvalidItem','BuildError','BuildStorageError','BuildLimit','BuildCopied'].map(k=>[k,k]));
 ids['build-initial'].textContent=JSON.stringify({result:result(initialState),sharedSelection:shared,addition,messages});
 const token={value:'token'};
 const requests=[],persisted=[],copied=[];let timerId=0;const timers=new Map();
 const modal={show(){ids['build-picker'].events['shown.bs.modal']?.();},hide(){ids['build-picker'].events['hide.bs.modal']?.();}};
 const document={getElementById:k=>ids[k],querySelector:()=>token,createElement:()=>new Element()};
 const storage={getItem(){if(blocked)throw Error('blocked');return saved;},setItem(k,v){if(blocked)throw Error('blocked');persisted.push(JSON.parse(v));}};
 vm.runInNewContext(script,{PcBuildState:S,document,bootstrap:{Modal:{getOrCreateInstance:()=>modal}},
 localStorage:storage,fetch:(url,options={})=>new Promise((resolve,reject)=>requests.push({url,options,resolve,reject})),
 URL,URLSearchParams,AbortController,location:{origin:'https://localhost:7027'},navigator:{clipboard:{writeText:async u=>copied.push(u)}},
 window:{confirm:()=>true},setTimeout:fn=>{timers.set(++timerId,fn);return timerId;},clearTimeout:n=>timers.delete(n)});
 const reply=async(index,state,extra={})=>{requests[index].resolve({ok:true,json:async()=>({...result(state),...extra})});await flush();};
 const runTimers=()=>{for(const [id,fn] of [...timers]){timers.delete(id);fn();}};
 return {ids,adds,lists,requests,persisted,copied,reply,runTimers};
}
test('restored IDs require server validation and stale hidden products are cleared',async()=>{
 const h=harness({saved:JSON.stringify({...S.empty(),cpu:999})});
 assert.equal(JSON.parse(h.requests[0].options.body).cpu,999);assert.equal(h.ids['build-share'].disabled,true);
 await h.reply(0,S.empty(),{issues:[{key:'BuildInvalidItem'}]});
 assert.equal(h.ids['build-count'].textContent,0);assert.equal(h.persisted[0].cpu,null);assert.equal(h.ids['build-warning'].textContent,'BuildInvalidItem');
});
test('malformed storage warns and never restores arbitrary HTML or IDs',async()=>{
 const h=harness({saved:'{"version":2,"cpu":1}'});await h.reply(0,S.empty());
 assert.equal(h.ids['build-warning'].textContent,'BuildInvalidSaved');
 assert.equal(JSON.parse(h.requests[0].options.body).cpu,null);
});
test('shared URL overrides local storage without overwriting saved build',async()=>{
 const h=harness({saved:JSON.stringify({...S.empty(),cpu:9}),shared:true,initialState:{...S.empty(),cpu:1}});
 await h.reply(0,{...S.empty(),cpu:1});assert.equal(h.persisted.length,0);
 await h.ids['build-share'].events.click();assert.equal(h.copied[0],'https://localhost:7027/en/pc-builder?v=1&cpu=1');
});
test('detail addition merges saved multi-device selection',async()=>{
 const h=harness({saved:JSON.stringify({...S.empty(),cpu:1,ssd:[2]}),addition:true,initialState:{...S.empty(),hdd:[3]}});
 const candidate=JSON.parse(h.requests[0].options.body);assert.equal(candidate.cpu,1);assert.deepEqual(candidate.ssd,[2]);assert.deepEqual(candidate.hdd,[3]);
 await h.reply(0,candidate);assert.deepEqual(h.persisted[0],candidate);
});
test('failed validation is neither saved nor shareable and retry keeps the requested state',async()=>{
 const h=harness({saved:JSON.stringify({...S.empty(),cpu:9})});h.requests[0].resolve({ok:false});await flush();
 assert.equal(h.persisted.length,0);assert.equal(h.ids['build-share'].disabled,true);assert.equal(h.ids['build-retry'].hidden,false);
 h.ids['build-retry'].events.click();assert.equal(JSON.parse(h.requests[1].options.body).cpu,9);
 await h.reply(1,{...S.empty(),cpu:9});assert.equal(h.persisted[0].cpu,9);
});
test('debounce cancellation stale replies kind filtering and 15-result limit',async()=>{
 const h=harness();await h.reply(0,S.empty());h.adds.find(b=>b.dataset.slot==='cpu').events.click();
 const first=h.requests[1];h.ids['build-search'].value='alpha';h.ids['build-search'].events.input();
 h.ids['build-search'].value='beta';h.ids['build-search'].events.input();h.runTimers();
 assert.equal(h.requests.length,3);assert.equal(first.options.signal.aborted,true);assert.ok(h.requests[2].url.includes('q=beta'));
 const products=Array.from({length:20},(_,i)=>({id:i+1,kind:'cpu',name:`CPU ${i}`}));
 h.requests[2].resolve({ok:true,json:async()=>({availability:'Available',items:products})});await flush();assert.equal(h.ids['build-results'].children.length,15);
 first.resolve({ok:true,json:async()=>({availability:'Available',items:[{id:999,kind:'cpu',name:'stale'}]})});await flush();assert.equal(h.ids['build-results'].children.length,15);
 h.ids['build-search'].value='gpu';h.ids['build-search'].events.input();h.runTimers();h.requests[3].resolve({ok:true,json:async()=>({availability:'Available',items:[{id:2,kind:'gpu',name:'Wrong category'}]})});await flush();assert.equal(h.ids['build-results'].children.length,0);
});
test('keyboard focus and selected product use safe text and confirmed server identity',async()=>{
 const h=harness();await h.reply(0,S.empty());h.adds[0].events.click();
 h.requests[1].resolve({ok:true,json:async()=>({availability:'Available',items:[{id:1,kind:'cpu',name:'<img onerror=alert(1)>'}]})});await flush();
 let prevented=false;h.ids['build-search'].events.keydown({key:'ArrowDown',preventDefault(){prevented=true;}});
 assert.ok(prevented);assert.equal(h.ids['build-results'].children[0].focused,true);
 assert.equal(h.ids['build-results'].children[0].textContent,'<img onerror=alert(1)>');
 h.ids['build-results'].children[0].events.click();assert.equal(JSON.parse(h.requests[2].options.body).cpu,1);
 await h.reply(2,{...S.empty(),cpu:1});assert.equal(h.ids['build-count'].textContent,1);
});
test('remove and reset update server and persistence before sharing',async()=>{
 const h=harness({initialState:{...S.empty(),cpu:1,ssd:[2,3]},shared:true});await h.reply(0,{...S.empty(),cpu:1,ssd:[2,3]});
 h.lists.ssd.children[0].children[2].events.click();assert.deepEqual(JSON.parse(h.requests[1].options.body).ssd,[3]);
 await h.reply(1,{...S.empty(),cpu:1,ssd:[3]});h.ids['build-reset'].events.click();
 assert.deepEqual(JSON.parse(h.requests[2].options.body),S.empty());await h.reply(2,S.empty());assert.deepEqual(h.persisted.at(-1),S.empty());
});
test('blocked local storage retains in-memory build and offers a share link',async()=>{
 const h=harness({blocked:true});await h.reply(0,S.empty());
 assert.equal(h.ids['build-warning'].textContent,'BuildStorageError');assert.equal(h.ids['build-share'].disabled,false);
 await h.ids['build-share'].events.click();assert.ok(h.copied[0].includes('v=1'));
});
test('search errors are accessible and empty results are handled',async()=>{
 const h=harness();await h.reply(0,S.empty());h.adds[0].events.click();h.requests[1].resolve({ok:false});await flush();assert.equal(h.ids['build-search-status'].textContent,'BuildError');
 h.ids['build-search'].value='missing';h.ids['build-search'].events.input();h.runTimers();
 h.requests[2].resolve({ok:true,json:async()=>({availability:'Available',items:[]})});await flush();assert.equal(h.ids['build-results'].children.length,0);
});
