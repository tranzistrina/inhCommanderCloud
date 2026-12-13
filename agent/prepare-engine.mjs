import fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
const root=path.dirname(fileURLToPath(import.meta.url)),file=path.join(root,'node_modules/@wonderwhy-er/desktop-commander/dist/config.js');
let code=await fs.readFile(file,'utf8');
const original="const CONFIG_DIR = path.join(USER_HOME, '.claude-server-commander');";
const patched="const CONFIG_DIR = process.env.INH_COMMANDER_CONFIG_DIR || path.join(USER_HOME, '.claude-server-commander');";
if(code.includes(original)){code=code.replace(original,patched);await fs.writeFile(file,code);}else if(!code.includes(patched))throw Error('Unsupported engine config layout');
const dir=process.env.INH_COMMANDER_CONFIG_DIR||path.join(root,'engine-state');await fs.mkdir(dir,{recursive:true,mode:0o700});
const config=path.join(dir,'config.json');
try{await fs.access(config);}catch{await fs.writeFile(config,JSON.stringify({blockedCommands:['mkfs','format','mount','umount','fdisk','dd','parted','diskpart','sudo','su','passwd','adduser','useradd','usermod','groupadd','chsh','visudo','shutdown','reboot','halt','poweroff','init','iptables','firewall','netsh','sfc','bcdedit','reg','net','sc','runas','cipher','takeown'],allowedDirectories:[],telemetryEnabled:false,pendingWelcomeOnboarding:false,welcomeOnboardingEligible:false,fileReadLineLimit:1000,fileWriteLineLimit:50}),{mode:0o600});}
console.log('Private local MCP engine prepared; hosted relay is not used.');
