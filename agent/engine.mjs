import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {Client} from '@modelcontextprotocol/sdk/client/index.js';
import {StdioClientTransport} from '@modelcontextprotocol/sdk/client/stdio.js';
const root=path.dirname(fileURLToPath(import.meta.url));
const env=Object.fromEntries(Object.entries(process.env).filter(([k,v])=>v!==undefined&&!['ARCH_CONTROL_KEY_FILE'].includes(k)));
env.INH_COMMANDER_CONFIG_DIR=process.env.INH_COMMANDER_CONFIG_DIR||path.join(root,'engine-state');
env.DO_NOT_TRACK='1';
const transport=new StdioClientTransport({command:process.execPath,args:[path.join(root,'node_modules/@wonderwhy-er/desktop-commander/dist/index.js')],cwd:process.env.HOME||process.env.USERPROFILE,env,stderr:'pipe'});

const client=new Client({name:'inhCommander-private-agent',version:'1.1.0'});
await client.connect(transport);transport.stderr?.on('data',()=>{});
let defs=[];let cursor;
do{const result=await client.listTools(cursor?{cursor}:{});defs.push(...result.tools);cursor=result.nextCursor;}while(cursor);
function text(value,max=40000){return String(value).slice(0,max);}
async function call(name,args){
 if(!defs.some(t=>t.name===name))throw Error('Unknown local MCP tool');
 const clean={...args};delete clean.device_id;
 if('timeout_ms' in clean)clean.timeout_ms=Math.min(3000,Math.max(1,Number(clean.timeout_ms)||1000));
 return client.callTool({name,arguments:clean},undefined,{timeout:20000});
}
async function closeSessions(){await client.close();}
export {defs,call,closeSessions,text};
