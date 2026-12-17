// An unattended widget must never launch a browser or open an authorization port.
const base=__dirname;
const local=require('node:module').createRequire(base+'/package.json');
const {LarkAuthHandlerLocal}=local('@larksuiteoapi/lark-mcp/dist/auth/handler/handler-local');
LarkAuthHandlerLocal.prototype.reAuthorize=async()=>({message:'请在设置中重新连接飞书'});
