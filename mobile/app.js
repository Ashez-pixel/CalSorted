'use strict';
const el=id=>document.getElementById(id);
const iso=t=>new Date(+t+8*3600000).toISOString();
const dateAt=t=>iso(t).slice(0,10);
const clock=s=>iso(s*1000).slice(11,16);
const offset=(day,n)=>new Date(Date.parse(day+'T12:00:00Z')+n*86400000).toISOString().slice(0,10);
const midnight=day=>Date.parse(day+'T00:00:00+08:00')/1000;
const buttons=['prev','next','today','refresh','day','done','save'];
let data,selected,busy=false;
let folded=new Set();
let lastSync=0;
try{folded=new Set(JSON.parse(localStorage.getItem('folded')||'[]'));}catch{}
const message={owner_only:'请先连接自己的 Tailscale 账号。',auth:'请在 Windows 端重新授权飞书。',credentials:'Windows 端尚未连接飞书。',network:'连接失败，请检查电脑、飞书和 Tailscale。',busy:'另一项操作正在进行，请稍后刷新。',readonly:'此日程只能查看。',repeat:'请在飞书中编辑重复日程。',stale:'日程已变化，请关闭后刷新。',ambiguous_or_changed:'日程已变化，请刷新。',uncertain:'写入结果待核实，请先刷新或在飞书查看。',incomplete_calendar:'部分日历读取不全，请刷新后再操作。',read_or_verify_failed:'读取或核验失败，请刷新。',invalid:'请检查日期和时间；同日可平移或单独改起止，跨日须保留原时间。',journal_failed:'记录写入失败，请先核对飞书中的实际时间。'};
function lock(value){busy=value;for(const id of buttons)el(id).disabled=value;}
async function api(body){
  let res;
  try{res=await fetch('/api/day',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});}catch{throw Error(body.op==='list'?'network':'uncertain');}
  try{return await res.json();}catch{throw Error(body.op==='list'?'network':'uncertain');}
}
function node(tag,text,cls){const n=document.createElement(tag);if(text!==undefined)n.textContent=text;if(cls)n.className=cls;return n;}
function openEvent(item,lane){
 if(busy)return;
 selected=item;el('detailStatus').textContent='';el('title').textContent=item.title;el('calendar').textContent=lane.name;
 el('slot').textContent=item.allDay?'全天':clock(item.start)+' – '+clock(item.end);
 el('notes').textContent=[item.place,item.notes].filter(Boolean).join('\n');
 el('done').textContent=item.done?'撤销完成':'标记已完成';el('done').hidden=!item.ref;
 const begin=midnight(data.day);
 el('edit').hidden=!item.ref||item.repeat||item.readOnly||item.allDay||item.start<begin||item.end>begin+86400;
 el('dest').value=data.day;el('start').value=clock(item.start);el('end').value=clock(item.end);el('sheet').showModal();
}
function positionEvents(events){
 const sorted=[...events].sort((a,b)=>a.start-b.start||a.end-b.end);
 const placed=[];let group=[],ends=[];
 function flush(){for(const v of group)placed.push({...v,count:ends.length});group=[];ends=[];}
 for(const item of sorted){
  if(group.length&&ends.every(e=>e<=item.start))flush();
  let col=ends.findIndex(e=>e<=item.start);if(col<0)col=ends.length;
  ends[col]=item.end;group.push({item,col});
 }
 flush();return placed;
}
function render(){
 const board=el('board');board.replaceChildren();const base=midnight(data.day);
 const times=data.cols.flatMap(l=>l.events.filter(i=>!i.allDay));
 const lo=Math.max(0,Math.min(8,...times.map(i=>Math.floor((i.start-base)/3600))));
 const hi=Math.min(24,Math.max(20,...times.map(i=>Math.ceil((i.end-base)/3600))));
 const height=(hi-lo)*64;
 const axis=node('div',undefined,'axis');axis.append(node('header','时间'),node('div','全天','all'));
 const ticks=node('div',undefined,'track');ticks.style.height=height+'px';
 for(let h=lo;h<hi;h++){const t=node('span',String(h).padStart(2,'0')+':00','tick');t.style.top=(h-lo)*64+'px';ticks.append(t);}axis.append(ticks);board.append(axis);
 for(const lane of data.cols){
  const compact=folded.has(lane.key),col=node('div',undefined,compact?'lane fold':'lane');
  const head=node('button',compact?lane.name.slice(0,2):lane.name,'laneHead');
  head.title=lane.name;head.append(node('small',lane.error?'读取失败':lane.events.filter(i=>i.done).length+' 完成 · '+lane.events.filter(i=>!i.done).length+' 待办'));
  head.onclick=()=>{if(compact)folded.delete(lane.key);else folded.add(lane.key);localStorage.setItem('folded',JSON.stringify([...folded]));render();};
  const all=node('div',undefined,'all'),track=node('div',undefined,'track');track.style.height=height+'px';
  for(const item of lane.events.filter(i=>i.allDay)){const b=node('button',(item.done?'✓ ':'')+item.title);b.onclick=()=>openEvent(item,lane);all.append(b);}
  for(const {item,col:index,count} of positionEvents(lane.events.filter(i=>!i.allDay))){
   const b=node('button',undefined,item.done?'event finished':'event');
   const y=Math.max(0,(item.start-base-lo*3600)/3600*64);
   b.style.top=y+'px';b.style.height=Math.max(8,Math.min(height-y,(item.end-base-lo*3600)/3600*64-y))+'px';
   b.style.left=(index*100/count)+'%';b.style.width=(100/count)+'%';
   b.append(node('b',(item.done?'✓ ':'')+clock(item.start)),document.createTextNode(item.title));b.onclick=()=>openEvent(item,lane);track.append(b);
  }
  col.append(head,all,track);board.append(col);
 }
}
async function refresh(day,quiet=false){
 if(busy||!day)return;lock(true);el('day').value=day;el('heading').textContent=(day===dateAt(Date.now())?'今天 · ':'')+day;
 if(!quiet){el('board').replaceChildren();data=null;el('status').textContent='正在读取飞书日历…';}
 try{const r=await api({day,op:'list'});if(!r.cols)throw Error(r.error||'network');data=r;
 if(localStorage.getItem('folded')===null && Array.isArray(r.folded))folded=new Set(r.folded);
 lastSync=Date.now();render();
 el('status').textContent=r.cols.some(l=>l.error)?'部分日历读取失败，请刷新。':r.cols.reduce((n,l)=>n+l.events.length,0)+' 项日程 · 北京时间';}
 catch(e){el('status').textContent=message[e.message]||'读取失败，请刷新。';}finally{lock(false);}
}
async function change(op){
 if(!selected||busy)return;
 const item=selected,req={day:data.day,op,ref:item.ref};
 if(op==='retime'){
  req.start=Date.parse(el('dest').value+'T'+el('start').value+':00+08:00')/1000;
  req.end=Date.parse(el('dest').value+'T'+el('end').value+':00+08:00')/1000;
  if(el('end').value==='00:00'&&el('start').value!=='00:00')req.end+=86400;
  if(!(req.start<req.end)){el('detailStatus').textContent=message.invalid;return;}
  if(!confirm('将「'+item.title+'」调整到 '+el('dest').value+' '+el('start').value+'–'+el('end').value+'？'))return;
 }
 lock(true);el('detailStatus').textContent='正在核对…';
 let target;
 try{
  while(true){
   const r=await api(req);
   if(r.error==='conflict'||r.error==='unchecked'){
    if(req.confirmConflict||!confirm(r.error==='conflict'?'目标时间有冲突，仍然改期？':'目标日历未能全部核对，仍然改期？'))break;
    req.confirmConflict=true;continue;
   }
   if(r.error==='guests'){if(req.confirmGuests||!confirm('此日程可能有其他参与人，仍然改期？'))break;req.confirmGuests=true;continue;}
   if(r.error||!r.verified)throw Error(r.error||'uncertain');
   target=op==='retime'?el('dest').value:req.day;el('sheet').close();break;
  }
  el('detailStatus').textContent='';
 }catch(e){el('detailStatus').textContent=message[e.message]||'操作失败，请核对后刷新。';}finally{lock(false);}
 if(target)await refresh(target);
}
el('prev').onclick=()=>refresh(offset(el('day').value,-1));el('next').onclick=()=>refresh(offset(el('day').value,1));
el('today').onclick=()=>refresh(dateAt(Date.now()));el('refresh').onclick=()=>refresh(el('day').value);el('day').onchange=e=>refresh(e.target.value);
el('done').onclick=()=>change(selected.done?'open':'done');el('save').onclick=()=>change('retime');
function autoRefresh(){
 if(!busy && data && !document.hidden && !el('sheet').open && Date.now()-lastSync>=60000)refresh(data.day,true);
}
document.addEventListener('visibilitychange',autoRefresh);setInterval(autoRefresh,60000);
refresh(dateAt(Date.now()));

