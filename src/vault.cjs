'use strict';
const path=require('node:path');
const fs=require('node:fs');
const {spawnSync}=require('node:child_process');
const file=path.join(process.env.LOCALAPPDATA,'CalSorted','app.dpapi');
function crypt(input,decrypt){
 const operation=decrypt
 ? "$b=[Convert]::FromBase64String($v);[Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect($b,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))"
 : "$b=[Text.Encoding]::UTF8.GetBytes($v);[Convert]::ToBase64String([Security.Cryptography.ProtectedData]::Protect($b,$null,[Security.Cryptography.DataProtectionScope]::CurrentUser))";
 const result=spawnSync(path.join(process.env.SystemRoot,'System32','WindowsPowerShell','v1.0','powershell.exe'),['-NoProfile','-Command',"Add-Type -AssemblyName System.Security;[Console]::InputEncoding=[Text.UTF8Encoding]::new($false);[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);$v=[Console]::In.ReadToEnd();"+operation],{input,encoding:'utf8',windowsHide:true,maxBuffer:8*1024*1024});
 if(result.status!==0)throw new Error('Windows encrypted OAuth store unavailable');
 return result.stdout.trim().replace(/^\uFEFF/,'');
}

function load(){
 const info=JSON.parse(crypt(fs.readFileSync(file,'utf8'),true));
 if(!info.APP_ID||!info.APP_SECRET)throw Error('credentials');
 return {APP_ID:info.APP_ID,APP_SECRET:info.APP_SECRET};
}
function save(info){
 const encrypted=crypt(JSON.stringify(info),false);
 if(!encrypted)throw Error('credentials');
 fs.mkdirSync(path.dirname(file),{recursive:true});
 fs.writeFileSync(file+'.tmp',encrypted);
 fs.renameSync(file+'.tmp',file);
}
module.exports={load,save,crypt};
