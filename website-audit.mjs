import { writeFile } from 'node:fs/promises';
const pages = await (await fetch('http://127.0.0.1:9225/json')).json();
const ws = new WebSocket(pages.find(p=>p.type==='page').webSocketDebuggerUrl);
await new Promise(r=>ws.addEventListener('open',r,{once:true}));
let id=0;
const pending=new Map();
let errors=[],logs=[];
ws.addEventListener('message',({data})=>{
  const m=JSON.parse(data);
  if(m.id){const p=pending.get(m.id); pending.delete(m.id);if(m.error)p.reject(m.error);else p.resolve(m.result);}
  if(m.method==='Runtime.exceptionThrown') errors.push(m.params.exceptionDetails.exception?.description||m.params.exceptionDetails.text);
  if(m.method==='Runtime.consoleAPICalled'){
    const s=m.params.args.map(a=>a.value||a.description||'').join(' ').replace(/access_token=[^\s&]+/g,'access_token=[REDACTED]');
    if(/SignalR|WebSocket|connection/i.test(s))logs.push(s);
  }
});
const call=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}));});
const pause=ms=>new Promise(r=>setTimeout(r,ms));
const evaluate=async expression=>(await call('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true})).result.value;
await call('Runtime.enable');await call('Page.enable');
await call('Page.navigate',{url:'http://127.0.0.1/login'});await pause(3500);
console.log('LOGIN PAGE',await evaluate('document.body.innerText.slice(0,350)'));
console.log('AUTH',await evaluate(`(async()=>{const r=await fetch('/api/auth/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({username:'admin',password:'admin'})});if(!r.ok)return r.status;const a=(await r.json()).data;localStorage.setItem('auth-storage',JSON.stringify({state:{...a,isAuthenticated:true},version:0}));return r.status})()`));
const results=[];
for(const path of ['/','/cameras','/history','/alerts','/users','/settings','/live']){
  errors=[];logs=[];
  await call('Page.navigate',{url:'http://127.0.0.1'+path});await pause(2600);
  const body=await evaluate('document.body.innerText.slice(0,650)');
  const item={path,body,errors:[...errors],connectionLogs:[...logs]};results.push(item);console.log(JSON.stringify(item));
}
await writeFile('C:/NCKH/website-audit-browser-results.json',JSON.stringify(results,null,2));
await evaluate(`(async()=>{const a=JSON.parse(localStorage.getItem('auth-storage')).state;await fetch('/api/auth/logout',{method:'POST',headers:{'Content-Type':'application/json',Authorization:'Bearer '+a.accessToken},body:JSON.stringify({refreshToken:a.refreshToken})});localStorage.clear()})()`);
await call('Browser.close');
