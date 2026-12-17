'use strict';
const assert=require('node:assert/strict');
const {retime,range}=require('./reader.cjs');
const day='2026-05-20',[base,end]=range(day);
const from=base+3600,to=from+1800;
const key='test';
const msg={day,op:'retime',key,from,to,start:from+600,end:to+600,title:'单次测试'};
function mock(options={}){
 const target={day,path:{calendar_id:'cal',event_id:'event_0'},item:{start:from,end:to,title:msg.title,...options.item}};
 let stored={summary:msg.title,event_id:'event_0',status:'confirmed',organizer_calendar_id:'cal',start_time:{timestamp:String(from),timezone:'Asia/Shanghai'},end_time:{timestamp:String(to),timezone:'Asia/Shanghai'},attendees:[],...options.remote};
 const calls=[];let writes=0;
 const api=async(name,args)=>{
  calls.push(name);
   if(name==='calendar_v4_calendar_list')return {calendar_list:[{calendar_id:'cal',role:'owner'}]};
   if(name==='calendar_v4_calendarEvent_instanceView'){
    if(options.partial)throw Error('network');
    return {items:options.busy?[{event_id:'busy',start_time:{timestamp:from+86400},end_time:{timestamp:to+86400}}]:[]};
   }
   assert.deepEqual(args.path,target.path);
  if(name==='calendar_v4_calendarEvent_get'){
   if(options.getFails&&writes)throw Error('network');
   return {event:stored};
  }
  assert.equal(name,'calendar_v4_calendarEvent_patch');
  assert.deepEqual(Object.keys(args.data).sort(),['end_time','need_notification','start_time']);
  assert.equal(args.data.need_notification,false);
  writes++;
  if(options.reject)throw Error('permission');
  if(!options.stale)stored={...stored,...args.data};
  if(options.timeout)throw Error('network');
  return {};
 };
 const execute=(change={})=>retime({...msg,...change},new Map([[key,target]]),api);
 return {execute,calls,get writes(){return writes},get stored(){return stored}};
}
(async()=>{
 let n=0;
 for(const change of [{},{start:from-600,end:to},{start:from,end:to+1200}]){
  const m=mock();const r=await m.execute(change);
  assert.equal(r.verified,true);assert.equal(m.writes,1);assert.equal(m.calls.length,3);assert.equal(Number(m.stored.start_time.timestamp),change.start??msg.start);
  assert.equal(Number(m.stored.end_time.timestamp),change.end??msg.end);assert.equal(m.stored.end_time.timezone,'Asia/Shanghai');
  await assert.rejects(()=>m.execute(change),/stale/);assert.equal(m.writes,1);n++;
 }
 for(const change of [{key:'unknown'},{title:'changed'},{start:to+4,end:to},{day:'2026-05-19'},{start:base-1,end:to},{start:from,end:end+1},{start:from,end:to},{start:from+60,end:to+120}]){
  const m=mock();await assert.rejects(()=>m.execute(change));assert.equal(m.calls.length,0);n++;
 }
 for(const remote of [{status:'cancelled'},{summary:'rename'},{end_time:{timestamp:to+60}},{organizer_calendar_id:'other'},{recurrence:'FREQ=DAILY'},{original_time:from},{is_exception:true}]){
  const m=mock({remote});await assert.rejects(()=>m.execute());assert.equal(m.writes,0);n++;
 }
 for(const remote of [{attendees:[{is_organizer:false}]},{has_more_attendee:true},{is_external:true}]){
  const m=mock({remote});assert.equal((await m.execute()).error,'guests');assert.equal(m.writes,0);assert.equal((await m.execute({confirmGuests:true})).verified,true);n++;
 }
 for(const item of [{readOnly:true},{allDay:true},{repeat:true}]){
  const m=mock({item});await assert.rejects(()=>m.execute());assert.equal(m.writes,0);n++;
 }
 const lost=mock({timeout:true});assert.equal((await lost.execute()).verified,true);assert.equal(lost.writes,1);n++;
 const forbidden=mock({reject:true});assert.equal((await forbidden.execute()).error,'permission');n++;
 for(const options of [{getFails:true},{stale:true},{timeout:true,stale:true}]){
  const m=mock(options);assert.equal((await m.execute()).error,'uncertain');assert.equal(m.writes,1);n++;
 }
 const shift=days=>({destination:new Date((base+28800+days*86400)*1000).toISOString().slice(0,10),start:from+days*86400,end:to+days*86400});
  for(const days of [1,-1,60,366]){
   const m=mock();const change=shift(days);
   assert.equal((await m.execute(change)).verified,true);assert.equal(m.writes,1);
   assert.equal(+m.stored.start_time.timestamp,change.start);assert.equal(+m.stored.end_time.timestamp,change.end);
   await assert.rejects(()=>m.execute(change),/stale/);n++;
  }
  for(const change of [{...shift(1),destination:day},{...shift(1),end:to+86430},{...shift(1),destination:'2026-02-30'},{...shift(1),start:from+86401,end:to+86401}]){
   const m=mock();await assert.rejects(()=>m.execute(change));assert.equal(m.writes,0);n++;
  }
  for(const opts of [{busy:true},{partial:true}]){
   const m=mock(opts);assert.equal((await m.execute(shift(1))).error,opts.busy?'conflict':'unchecked');assert.equal(m.writes,0);
   assert.equal((await m.execute({...shift(1),confirmConflict:true})).verified,true);n++;
  }
  const shared=mock({busy:true,remote:{is_external:true}});
  assert.equal((await shared.execute({...shift(1),confirmConflict:true})).error,'guests');
  assert.equal(shared.writes,0);assert.equal((await shared.execute({...shift(1),confirmConflict:true,confirmGuests:true})).verified,true);n++;
  console.log(n+' retime cases passed');
})().catch(e=>{console.error(e);process.exitCode=1});
