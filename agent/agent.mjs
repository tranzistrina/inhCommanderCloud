import fs from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import {call,closeSessions} from './engine.mjs';
const config=JSON.parse(await fs.readFile(process.argv[2]||path.join(os.homedir(),'Library/Application Support/inhCommander/agent.json'),'utf8'));
const key=config.tokenFile?(await fs.readFile(config.tokenFile,'utf8')).trim():String(config.token||'').trim(),base=new URL(config.serverUrl);
if(base.protocol!=='https:'||base.username||base.password||key.length<40)throw Error('Invalid secure agent configuration');
let stopped=false;
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function request(endpoint,body,timeout=30000){
 const response=await fetch(new URL(endpoint,base),{method:'POST',headers:{'Content-Type':'application/json','Authorization':'Bearer '+key,'X-Device-Id':config.deviceId},body:JSON.stringify(body),signal:AbortSignal.timeout(timeout)});
 if(response.ok&&endpoint==='/agent/poll')console.log(JSON.stringify({type:'connected',at:new Date().toISOString()}));
 if(!response.ok){const e=Error('Agent HTTP '+response.status);e.status=response.status;throw e;}return response.json();
}
const completed=new Map();
process.on('SIGTERM',stop);process.on('SIGINT',stop);
while(!stopped){
 try{
  const {job}=await request('/agent/poll',{});if(!job)continue;
  let result=completed.get(job.id);
  if(!result){try{result={id:job.id,result:await call(job.name,job.args||{})};}catch(e){result={id:job.id,error:String(e.message||e).slice(0,2000)};}completed.set(job.id,result);while(completed.size>1000)completed.delete(completed.keys().next().value);}
  for(let i=0;i<5;i++){try{await request('/agent/result',result,10000);break;}catch(e){if(e.status===410||e.status===403)break;await sleep(Math.min(5000,1000*(i+1)));}}
 }catch(e){console.log(JSON.stringify({type:'retrying'}));await sleep(3000);}
}
async function stop(){stopped=true;setTimeout(()=>process.exit(0),3000).unref();await closeSessions();process.exit(0);}
