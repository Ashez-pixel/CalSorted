'use strict';
// Local stdio only. The official Lark MCP handles OAuth and recurrence expansion.
const path=require('node:path');
const {createRequire}=require('node:module');
const base=__dirname;
const local=createRequire(path.join(base,'package.json'));
const {Client}=local('@modelcontextprotocol/sdk/client/index.js');
const {StdioClientTransport}=local('@modelcontextprotocol/sdk/client/stdio.js');
const {createHash}=require('node:crypto');
const err=code=>{throw new Error(code)};
function connect(){
 let info;
 try{info=require('./vault.cjs').load()}catch{err('credentials')}
 const t=new StdioClientTransport({command:process.execPath,args:['--require',path.join(base,'local-auth-store.cjs'), '--require',path.join(__dirname,'unattended.cjs'),local.resolve('@larksuiteoapi/lark-mcp/dist/cli.js'),'mcp','--oauth','--token-mode','user_access_token','--tools','calendar.v4.calendar.list,calendar.v4.calendarEvent.instanceView,calendar.v4.calendarEvent.get,calendar.v4.calendarEvent.patch','--scope','offline_access,calendar:calendar:read,calendar:calendar','--language','zh'],stderr:'ignore',env:{...info,SystemRoot:process.env.SystemRoot,LOCALAPPDATA:process.env.LOCALAPPDATA,LARK_DOMAIN:'https://open.feishu.cn',LARK_TOKEN_MODE:'user_access_token'}});
 const client=new Client({name:'calsorted',version:'1.0.0'});
 return [client,client.connect(t)];
}
let client;
async function read(name,args){
 const r=await client.callTool({name,arguments:{...args,useUAT:true}},undefined,{timeout:16000});
 const raw=r.content?.find(x=>x.type==='text')?.text||'';
 let data;
 try{data=JSON.parse(raw)}catch{err(/authorize|登录|授权|token/i.test(raw)?'auth':'network')}
 if(data.code||r.isError)err(/authorize|登录|授权|token/i.test(data.msg||'')?'auth':data.code===99991672?'permission':'api');
 return data.data||data;
}
function range(day){
 const start=Date.parse(day+'T00:00:00+08:00')/1000;
 if(!/^\d{4}-\d\d-\d\d$/.test(day)||!Number.isFinite(start)||new Date((start+28800)*1000).toISOString().slice(0,10)!==day)err('date');
 return [start,start+86400];
}
function event(e,start,end,calendar=""){
 if(['cancelled','canceled'].includes(e.status)||e.is_deleted||e.self_attendee_status==='decline')return;
 const stamp=t=>t?.date?range(t.date)[0]:Number(t?.timestamp);
 const s=stamp(e.start_time), a=!!e.start_time?.date;
 let f=stamp(e.end_time);
 if(!Number.isFinite(s)||!Number.isFinite(f))err('format');
 if(a&&f<=s)f=s+86400;
 if(s>=end||f<start||(f===start&&s<start))return;
 const instance=Number(e.original_time)|| (e.recurrence?s:0);
 const key=e.event_id?createHash('sha256').update(JSON.stringify([calendar,e.event_id,instance])).digest('hex'):'';
 const link=e.event_id&&!instance?createHash('sha256').update(e.event_id).digest('hex'):'';
 return {key,link,title:(e.summary||'忙碌').trim(),start:s,end:f,allDay:a,place:e.location?.name||e.location?.address||'',notes:(e.description||'').replace(/<br\s*\/?>/gi,'\n').replace(/<[^>]*>/g,'').replace(/&nbsp;/g,' ').trim().slice(0,8000),repeat:!!e.recurrence||!!Number(e.original_time),online:!!e.vchat?.meeting_url};
}
const targets=new Map();
async function load(day,index=targets,call=read,days=1){
 index.clear();
 if(!Number.isInteger(days)||days<1||days>7)err('invalid');
 const [start]=range(day),end=start+days*86400;
 const calendars=new Map();let page_token;
 do{
  const r=await call('calendar_v4_calendar_list',{params:{page_size:100,page_token}});
  if(!Array.isArray(r.calendar_list))err('format');
  for(const c of r.calendar_list)if(!c.is_deleted&&!c.is_hidden&&c.role!=='unknown'&&c.calendar_id)calendars.set(c.calendar_id,c);
  page_token=r.has_more?r.page_token:undefined;
 }while(page_token);
 if(!calendars.size)err('empty');
 const cols=[];
 for(const c of calendars.values()){
  const key=createHash('sha256').update(c.calendar_id).digest('hex').slice(0,24);
  const col={key,name:c.summary_alias||(c.type==='primary'?'主日历':c.summary)||'共享日历',events:[]};
  try{
   const r=await call('calendar_v4_calendarEvent_instanceView',{path:{calendar_id:c.calendar_id},params:{start_time:String(start),end_time:String(end)}});
   if(r.has_more||r.page_token||r.next_page_token||r.items?.length>=1000)err('format');
   if(!Object.keys(r).length||r.items===null)r.items=[]; if(!Array.isArray(r.items))err('format');
   col.events=r.items.map(e=>{
    const item=event(e,start,end,key);
    if(!item)return;
    item.readOnly=!['owner','writer'].includes(c.role);
    item.repeat=!!(item.repeat||e.is_exception);
    if(item.key){
     const target={day,item,path:{calendar_id:c.calendar_id,event_id:e.event_id}};
     index.set(item.key,index.has(item.key)?null:target);
    }
    return item;
   }).filter(Boolean).sort((a,b)=>Number(b.allDay)-Number(a.allDay)||a.start-b.start||a.end-b.end);
  }catch(e){if(e.message==='auth')throw e;col.error=reason(e)}
  cols.push(col);
 }
 return {day,cols:cols.sort((a,b)=>a.name.localeCompare(b.name,'zh')||a.key.localeCompare(b.key))};

}
async function current(target,call){
 const {path,item}=target;
 const r=await call('calendar_v4_calendarEvent_get',{path,params:{need_attendee:true}});
 const e=r.event;
 if(!e||e.event_id!==path.event_id||e.status==='cancelled'||e.is_deleted||e.start_time?.date||e.end_time?.date)err('stale');
 if(e.recurrence||Number(e.original_time)||e.is_exception||item.repeat)err('repeat');
 if(item.readOnly||e.organizer_calendar_id!==path.calendar_id)err('readonly');
 return e;
}
const sameTime=(e,s,f)=>Number(e.start_time?.timestamp)===s&&Number(e.end_time?.timestamp)===f;
async function retime(msg,cache=targets,call=read){
 const {day,key,from,to,start,end,confirmGuests}=msg;
 const [lo,hi]=range(day);
  const destination=msg.destination??day;
  const [destLo,destHi]=range(destination);
  const batch=msg.op==='reschedule';
  if(batch&&(start<=Math.floor(Date.now()/1000)||end-start!==to-from||to>Date.now()/1000||start<=to||destination<'1971-01-01'||destination>'2099-12-31'||(msg.life!==true&&new Date((destLo+28800)*1000).getUTCDay()===0)||msg.confirmGuests||msg.confirmConflict))err('invalid');
  if(!batch&&destination!==day&&(destination<'1971-01-01'||destination>'2099-12-31'||start-from!==destLo-lo||end-to!==destLo-lo))err('invalid');
 const target=cache.get(key);
 if(!target||target.day!==day||target.item.start!==from||target.item.end!==to||target.item.title!==msg.title)err('stale');
 if(target.item.allDay||target.item.repeat||target.item.readOnly)err('readonly');
 if(![start,end,from,to].every(Number.isSafeInteger)||from<lo||to>hi||from>=to||start<destLo||end>destHi||start>=end||
  (start===from&&end===to)||(start!==from&&end!==to&&end-start!==to-from))err('invalid');
 if(batch||destination!==day&&msg.confirmConflict!==true){
   // Read into a separate index. A destination lookup must not replace the original edit target.
   const {cols}=await load(destination,new Map(),call);
   if(cols.some(c=>c.error))return {day,error:'unchecked'};
   if(cols.some(c=>c.events.some(i=>(batch||!i.allDay)&&i.key!==key&&i.start<end+(batch?600:0)&&i.end>start-(batch?600:0))))return {day,error:'conflict'};
  }
  const e=await current(target,call);
 if(!sameTime(e,from,to)||(e.summary||'忙碌').trim()!==msg.title)err('stale');
 if((e.has_more_attendee||e.is_external||!Array.isArray(e.attendees)||e.attendees.some(a=>!a.is_organizer))&&confirmGuests!==true)
  return {day,error:'guests'};
 const time=(timestamp,old)=>({timestamp:String(timestamp),timezone:old.timezone||'Asia/Shanghai'});
 const data={start_time:time(start,e.start_time),end_time:time(end,e.end_time),need_notification:false};
 let writeError='';
 try{await call('calendar_v4_calendarEvent_patch',{path:target.path,data})}
 catch(ex){writeError=reason(ex)}
 // A lost response does not imply that the edit failed. Never repeat the write.
 try{
  const after=await current(target,call);
  if(sameTime(after,start,end)){
   target.item={...target.item,start,end};
   if(destination!==day)cache.delete(key);
   return {day,verified:true,start,end};
  }
  if(sameTime(after,from,to)&&['permission','auth','api'].includes(writeError))return {day,error:writeError};
 }catch{}
 return {day,error:'uncertain'};
}
async function probe(){
 const {tools}=await client.listTools();
 const available=tools.map(t=>t.name);
 console.log(JSON.stringify({patch:available.includes("calendar_v4_calendarEvent_patch"),get:available.includes("calendar_v4_calendarEvent_get"),create:available.some(t=>t.endsWith("_create")),remove:available.some(t=>t.endsWith("_delete"))}));
 let eligible=0,shared=0,skipped=0;const errors={};
 for(const t of targets.values()){
  if(!t||t.item.allDay||t.item.repeat||t.item.readOnly){skipped++;continue;}
  try{
   const e=await current(t,read);
   if(!sameTime(e,t.item.start,t.item.end)||(e.summary||'忙碌').trim()!==t.item.title)err('stale');
   eligible++;if(!Array.isArray(e.attendees)||e.attendees.length>0)shared++;
  }catch(e){const k=reason(e);errors[k]=(errors[k]||0)+1}
 }
 console.log(JSON.stringify({eligible,shared,skipped,errors}));
}
function reason(e){return ['credentials','date','auth','network','format','permission','empty','api','readonly','repeat','stale','invalid'].includes(e.message)?e.message:'network'}
async function run(){
 const lines=require('node:readline').createInterface({input:process.stdin});
 try{
  for await(const line of lines){
   const msg=line.startsWith('{')?JSON.parse(line):null;
   const day=msg?msg.day:line;
   let data;
   try{
    if(!client){const [c,ready]=connect();client=c;await ready}
    if(!msg)data=await load(day);
    else if(msg.op==='window')data=await load(day,new Map(),read,msg.days);
    else if(msg.op==='retime'||msg.op==='reschedule')data=await retime(msg);
    else err('invalid');
    if(!msg&&process.argv.includes('--check-edit')){await probe();continue;}
   }catch(e){data={day,error:reason(e)};await client?.close().catch(()=>{});client=null}
   if(process.argv.includes('--check'))console.log(JSON.stringify({error:data.error,identified:data.cols?.flatMap(c=>c.events).filter(e=>e.key).length,counts:data.cols?.map(c=>c.error||c.events.length)}));
   else process.stdout.write(JSON.stringify(data)+'\n');
  }
 }finally{await client?.close().catch(()=>{})}
}
module.exports={event,range,retime,load};
if(require.main===module)run().catch(()=>process.exit(2));
