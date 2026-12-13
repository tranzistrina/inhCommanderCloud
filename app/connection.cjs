const KEY_PREFIX='inhc1_';
function parseConnectionKey(value){
 const text=String(value||'').trim();if(!text.startsWith(KEY_PREFIX)||text.length>4096)throw Error('Вставьте ключ подключения, полученный на сайте inhCommander');
 let config;try{config=JSON.parse(Buffer.from(text.slice(KEY_PREFIX.length),'base64url').toString('utf8'));}catch{throw Error('Ключ подключения повреждён');}
 const u=new URL(String(config.serverUrl||''));if(u.protocol!=='https:'||u.username||u.password||u.search||u.hash||u.pathname!=='/')throw Error('В ключе указан некорректный адрес шлюза');
 if(!/^[a-zA-Z0-9_-]{1,80}$/.test(config.deviceId||'')||!/^[a-f0-9]{64}$/.test(config.token||''))throw Error('Ключ подключения повреждён');
 return {serverUrl:u.origin,deviceId:config.deviceId,token:config.token};
}
module.exports={parseConnectionKey};
