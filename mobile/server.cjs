'use strict';
const http = require('node:http');
const path = require('node:path');
const fs = require('node:fs');
const {spawn} = require('node:child_process');
const files = new Map([
  ['/', ['index.html','text/html; charset=utf-8']], ['/app.js',['app.js','text/javascript; charset=utf-8']],
  ['/app.css',['app.css','text/css; charset=utf-8']], ['/manifest.webmanifest',['manifest.webmanifest','application/manifest+json']],
  ['/icon.png',['icon.png','image/png']]
]);
function bridge(payload) {
  return new Promise((resolve,reject) => {
    const child = spawn('dotnet',[path.join(__dirname,'../build/CalSorted.dll'),'mobile'],
      {windowsHide:true,stdio:['pipe','pipe','ignore']});
    let output='';
    const timer=setTimeout(()=>child.kill(),125000);
    child.stdout.setEncoding('utf8').on('data', s=>{output+=s;if(output.length>8e6) child.kill();});
    child.stdin.on('error',()=>{});
    child.on('error',e=>{clearTimeout(timer);reject(e);});
    child.on('close',()=>{clearTimeout(timer);try{resolve(JSON.parse(output));}catch(e){reject(e);}});
    child.stdin.end(JSON.stringify(payload));
  });
}
function createServer(origin,login,run=bridge) {
  let busy=false;
  return http.createServer(async(req,res)=>{
    const send=(status,data)=>{res.writeHead(status,{'Content-Type':'application/json'});res.end(JSON.stringify(data));};
    res.setHeader('Cache-Control','no-store');
    res.setHeader('X-Content-Type-Options','nosniff');
    res.setHeader('Referrer-Policy','no-referrer');
    res.setHeader('Content-Security-Policy',"default-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'; style-src 'self' 'unsafe-inline'");
    if (!login || req.headers['tailscale-user-login']!==login) return send(403,{error:'owner_only'});
    if (req.method==='GET' && files.has(req.url)) {
      const [name,type]=files.get(req.url);
      try {const asset=fs.readFileSync(path.join(__dirname,name));res.writeHead(200,{'Content-Type':type});res.end(asset);}
      catch {send(500,{error:'missing_asset'});}
      return;
    }
    if(req.url!=='/api/day'||req.method!=='POST')return send(404,{error:'not_found'});
    if(req.headers.origin!==origin || req.headers['content-type']!=='application/json')return send(403,{error:'origin'});
    try{
      let raw=''; for await (const chunk of req){raw+=chunk;if(raw.length>2048)return send(413,{error:'invalid'});}
      const body=JSON.parse(raw);
      if(!body||!/^\d{4}-\d{2}-\d{2}$/.test(body.day)||!['list','done','open','retime'].includes(body.op))return send(400,{error:'invalid'});
      if(body.op!=='list' && !/^[0-9a-f]{20}$/.test(body.ref))return send(400,{error:'invalid'});
      if(body.op==='retime' && ![body.start,body.end].every(Number.isSafeInteger))return send(400,{error:'invalid'});
      if(busy)return send(409,{error:'busy'});
      busy=true;
      try{send(200,await run(body));}catch{send(502,{error:body.op==='list'?'network':'uncertain'});}finally{busy=false;}
    } catch {send(400,{error:'invalid'});}
  });
}
if(require.main===module){
  const origin=process.env.CALSORTED_ORIGIN, user=process.env.CALSORTED_OWNER;
  if(!origin||!user)throw Error('Set CALSORTED_ORIGIN and CALSORTED_OWNER first.');
  createServer(origin,user).listen(48763,'127.0.0.1');
}
module.exports={createServer};

