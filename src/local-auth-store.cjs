// Official OAuth store, encrypted with Windows DPAPI for the current user.
const path=require('node:path');
const fs=require('node:fs');
const base=path.join(process.env.LOCALAPPDATA,'CalSorted','oauth');
const file=path.join(base,'storage.dpapi');
const constants=require('@larksuiteoapi/lark-mcp/dist/utils/constants');
constants.ENV_PATHS.data=base;
constants.ENV_PATHS.log=path.join(base,'logs');
// The optional native keytar binding is intentionally not installed.
// Use Windows DPAPI even on machines with an existing global MCP profile.
const {logger,LogLevel}=require('@larksuiteoapi/lark-mcp/dist/utils/logger');
logger.setLevel(LogLevel.ERROR);
const {StorageManager,storageManager}=require('@larksuiteoapi/lark-mcp/dist/auth/utils/storage-manager');
const {crypt}=require('./vault.cjs');
Object.defineProperty(StorageManager.prototype,'storageFile',{get(){return file;}});
StorageManager.prototype.initializeEncryption=async function(){
 this.encryptionUtil={encrypt:value=>crypt(value,false),decrypt:value=>crypt(value,true)};
};
// The exported singleton starts initialization during require(). Wait for that
// attempt before replacing it, so a late vault error cannot undo DPAPI setup.
const initialAttempt=storageManager.initializePromise;
storageManager.initialize=async function(){
 await initialAttempt;
 await this.initializeEncryption();
 fs.mkdirSync(base,{recursive:true});
 this.isInitializedStorageSuccess=true;
};
