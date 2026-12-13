const byId = id => document.getElementById(id);
chrome.storage.local.get(null).then(p => {
  for(const id of ["paused","titles"]){
    const el=byId(id); el.checked=!!p[id]; el.onchange=()=>chrome.storage.local.set({[id]:el.checked});
  }
  byId("exclude").value=p.exclude||"";
  byId("exclude").oninput=e=>chrome.storage.local.set({exclude:e.target.value.trim().toLowerCase()});
});
function status(){chrome.runtime.sendMessage({status:true}).then(m=>byId("state").textContent=
 !m.ready?"等待时迹启动、恢复或启用连接":byId("paused").checked?"已暂停网站记录":"已连接本机时迹");}
status();setInterval(status,1500);
