'use strict';
const {load,range,retime}=require('./reader.cjs');
const assert=require('node:assert/strict');
const day='2020-01-01',from=range(day)[0]+9*3600,to=from+1800;
const key='key';
const sunday='2099-01-04',monday='2099-01-05';
assert.equal(new Date(sunday).getUTCDay(),0);
function fixture(opts={}){
 let writes=0;
 const path={calendar_id:'cal',event_id:'id'};
 const source={day,path,item:{title:'fixture',start:from,end:to}};
 let live={event_id:'id',summary:'fixture',organizer_calendar_id:'cal',start_time:{timestamp:from},end_time:{timestamp:to},attendees:[],...opts.remote};
 const api=async(name,args)=>{
  if(name==='calendar_v4_calendar_list')return {calendar_list:[{calendar_id:'cal',role:'owner'}]};
  if(name==='calendar_v4_calendarEvent_instanceView'){
   if(opts.error)throw Error("network");
   if(opts.days)assert.equal(args.params.end_time-args.params.start_time,opts.days*86400);
   return {items:opts.busy?[{event_id:'other',start_time:{timestamp:opts.busy},end_time:{timestamp:opts.busy+600}}]:[],has_more:opts.more};
  }
  assert.deepEqual(args.path,path);
  if(name==='calendar_v4_calendarEvent_get')return {event:live};
  assert.equal(name,'calendar_v4_calendarEvent_patch');writes++;
  assert.deepEqual(Object.keys(args.data).sort(),['end_time','need_notification','start_time']);
  if(!opts.lost)live={...live,...args.data};
  return {};
 };
 const run=(date=monday,delta={})=>{
  const start=range(date)[0]+14*3600;
  return retime({op:'reschedule',day,from,to,start,end:start+1800,destination:date,key,title:'fixture',...delta},new Map([[key,source]]),api)
 };
 return {api,run,get writes(){return writes}};
}
(async()=>{
 const good=fixture();assert.equal((await good.run()).verified,true);assert.equal(good.writes,1);
 const personal=fixture();assert.equal((await personal.run(sunday,{life:true})).verified,true);
 const bad=fixture();
 await assert.rejects(()=>bad.run(sunday),/invalid/);
 await assert.rejects(()=>bad.run(monday,{confirmConflict:true}),/invalid/);
 await assert.rejects(()=>bad.run(monday,{confirmGuests:true}),/invalid/);
 await assert.rejects(()=>bad.run(monday,{end:to}),/invalid/);
 await assert.rejects(()=>bad.run(day),/invalid/);
 assert.equal(bad.writes,0);
 for(const [opts,reason] of [[{error:true},'unchecked'],[{more:true},'unchecked'],[{busy:range(monday)[0]+14*3600},'conflict'],[{busy:range(monday)[0]+14*3600+2100},'conflict'],[{remote:{attendees:[{is_organizer:false}]}},'guests']]){
  const f=fixture(opts);assert.equal((await f.run()).error,reason);assert.equal(f.writes,0);
 }
 const lost=fixture({lost:true});assert.equal((await lost.run()).error,'uncertain');assert.equal(lost.writes,1);
 await assert.rejects(()=>fixture({remote:{summary:'changed'}}).run(),/stale/);
 assert.equal((await load(day,new Map(),fixture({days:7}).api,7)).cols.length,1);
 await assert.rejects(()=>load(day,new Map(),fixture().api,8),/invalid/);
 console.log("review MCP tests passed");
})().catch(e=>{console.error(e);process.exitCode=1});
