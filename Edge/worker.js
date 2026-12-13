let port, serial = 0, ready = false;
const session = chrome.storage.session.get("run").then(async ({run}) => {
  if (run) return run;
  const value = crypto.randomUUID().slice(0, 8);
  await chrome.storage.session.set({run:value});
  return value;
});

function activity(win, prefs, run) {
  const tab = win?.tabs?.find(t => t.active);
  if (!win?.focused || win.incognito || !tab || tab.incognito || prefs.paused) return {};
  let url;
  try { url = new URL(tab.url); } catch { return {}; }
  if (!["http:", "https:"].includes(url.protocol)) return {};
  const site = url.hostname.replace(/^www\./, "");
  if ((prefs.exclude || "").split(/[\s,，]+/).some(s => s && (s === site || site.endsWith("." + s)))) return {};
  const page = run + "-" + tab.id;
  return {site, page, title:prefs.titles ? (tab.title || "").slice(0,100) : ""};
}

async function sync() {
  if (!port) return;
  const token = ++serial;
  let msg = {};
  try {
    const [w, prefs, run] = await Promise.all([
      chrome.windows.getLastFocused({populate:true}), chrome.storage.local.get(null), session
    ]);
    msg = activity(w,prefs,run);
  } catch {}
  if (token === serial && port) port.postMessage(msg);
}
function connect() {
  if (port) return;
  port = chrome.runtime.connectNative("com.winlogger.edge");
  port.onDisconnect.addListener(() => { void chrome.runtime.lastError; port = null; ready = false; });
  port.onMessage.addListener(m => { ready = m.active === true; });
  sync();
}
chrome.windows.onFocusChanged.addListener(sync);
chrome.tabs.onActivated.addListener(sync);
chrome.tabs.onUpdated.addListener((id,change,tab) => {
  if (tab.active && ("url" in change || "title" in change)) sync();
});
chrome.tabs.onRemoved.addListener(sync);
chrome.storage.onChanged.addListener(sync);
chrome.runtime.onMessage.addListener((m,s,reply) => { connect();sync();reply({ready}); });
chrome.alarms.onAlarm.addListener(connect);
chrome.alarms.create("retry",{periodInMinutes:1});
setInterval(sync,2000);
connect();
