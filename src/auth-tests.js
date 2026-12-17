'use strict';
// Synthetic data in an isolated Windows profile directory. No network or browser.
const assert=require('node:assert/strict');
const fs=require('node:fs');
const os=require('node:os');
const path=require('node:path');
const root=fs.mkdtempSync(path.join(os.tmpdir(),'CalSortedTest-'));
process.env.LOCALAPPDATA=root;
const vault=require('./vault.cjs');
const fake={APP_ID:'example',APP_SECRET:'demo-only-示例'};
async function test(){
 assert.throws(()=>vault.load());
 vault.save(fake);
 assert.deepEqual(vault.load(),fake);
 assert.ok(!fs.readFileSync(path.join(root,'CalSorted','app.dpapi'),'utf8').includes('demo-only'));
 require('./local-auth-store.cjs');
 const {storageManager}=require('@larksuiteoapi/lark-mcp/dist/auth/utils/storage-manager');
 await storageManager.initialize();
 const data={tokens:{sample:'fake-entry'},clients:{}};
 await storageManager.saveStorageData(data);
 assert.match(storageManager.storageFile,/CalSorted[\\/]oauth[\\/]storage\.dpapi$/);
 assert.ok(!fs.readFileSync(storageManager.storageFile,'utf8').includes('fake-entry'));
 assert.deepEqual(await storageManager.loadStorageData(),data);
 console.log('6 local storage checks passed');
}
test().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>fs.rmSync(root,{recursive:true,force:true}));
