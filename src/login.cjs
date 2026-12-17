'use strict';
// This process handles one interactive sign-in. Never print credentials or forward
// them as command line arguments. The official login handler exits after OAuth.
const fs=require('node:fs');
const vault=require('./vault.cjs');
async function login(){
 const input=JSON.parse(fs.readFileSync(0,'utf8').replace(/^\uFEFF/,''));
 const info=input.reuse?vault.load():{APP_ID:input.id,APP_SECRET:input.secret};
 if(!/^cli_[a-zA-Z0-9_-]+$/.test(info.APP_ID)||!info.APP_SECRET)throw Error('credentials');
 require('./local-auth-store.cjs');
 await require('@larksuiteoapi/lark-mcp/dist/auth/utils/storage-manager').storageManager.initialize();
 const {LoginHandler}=require('@larksuiteoapi/lark-mcp/dist/cli/login-handler');
 let authenticated=false;
 const check=LoginHandler.checkTokenWithTimeout.bind(LoginHandler);
 LoginHandler.checkTokenWithTimeout=async(...args)=>{
  authenticated=await check(...args);
  if(authenticated)vault.save(info);
  return authenticated;
 };
 await LoginHandler.handleLogin({appId:info.APP_ID,appSecret:info.APP_SECRET,
  domain:'https://open.feishu.cn',host:'localhost',port:'3000',timeout:120000,
  scope:['offline_access','calendar:calendar:read','calendar:calendar']});
 if(!authenticated)process.exitCode=1;
}
login().catch(()=>{process.exitCode=1});
