const assert = require("node:assert/strict");
const vm = require("node:vm");
const fs = require("node:fs");
const crypto = require("node:crypto");
const cp = require("node:child_process");
const path = require("node:path");
const root = path.resolve(__dirname,"..");
const manifest = require("../Edge/manifest.json");
const id = crypto.createHash("sha256").update(Buffer.from(manifest.key,"base64")).digest("hex").slice(0,32)
 .replace(/./g,c=>String.fromCharCode(97+parseInt(c,16)));
const origin = "chrome-extension://"+id+"/";
assert(fs.readFileSync(path.join(root,"EdgeLink.cs"),"utf8").includes(origin));
const noop={addListener(){}};

const mock = {chrome:{
 storage:{session:{get:async()=>({run:"fake"})},local:{get:async()=>({})},onChanged:noop},
 tabs:{onActivated:noop,onUpdated:noop,onRemoved:noop},
 windows:{onFocusChanged:noop,getLastFocused:async()=>({})},
 runtime:{onMessage:noop,connectNative:()=>({onMessage:noop,onDisconnect:noop,postMessage(){}})},
 alarms:{onAlarm:noop,create(){}}
},URL,setInterval(){}};
vm.runInNewContext(fs.readFileSync(path.join(root,"Edge/worker.js"),"utf8"),mock);
const tab={id:5,url:"https://www.example.org/private?user=abc#secret",title:"private title",active:true};
const win={focused:true,tabs:[{active:false},tab]};
const data=(w,p={})=>JSON.parse(JSON.stringify(mock.activity(w,p,"abc")));
const sample=data(win);
assert.deepEqual(sample,{site:"example.org",page:"abc-5",title:""});
assert.equal(data(win,{titles:true}).title,tab.title);
for (const w of [{...win,focused:false},{...win,incognito:true},{...win,tabs:[{...tab,incognito:true}]},{...win,tabs:[{...tab,url:"edge://settings/"}]}])assert.deepEqual(data(w),{});
assert.deepEqual(data(win,{paused:true}),{});
assert.deepEqual(data(win,{exclude:"example.org"}),{});
assert.deepEqual(data({...win,tabs:[{...tab,url:"https://sub.example.org/"}]},{exclude:"example.org"}),{});
if(process.argv[2]){
 const bytes=Buffer.from(JSON.stringify({})), n=Buffer.alloc(4);n.writeUInt32LE(bytes.length);
 const exe=path.resolve(process.argv[2]);
 function send(from){
  const r=cp.spawnSync(exe,[from],{input:Buffer.concat([n,bytes]),windowsHide:true,timeout:4000,env:{...process.env,SHIJI_BRIDGE_TEST:crypto.randomUUID()}});
  assert.equal(r.status,0);return r.stdout;
 }
 assert.equal(send("chrome-extension://invalid/").length,0);
 const result=send(origin);
 assert.equal(result.readUInt32LE(),result.length-4);
 assert.equal(typeof JSON.parse(result.subarray(4)).active,"boolean");
}
console.log("Edge filtering, ID and protocol checks passed");
