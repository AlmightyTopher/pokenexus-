const inWebView = typeof window.chrome !== "undefined" && !!window.chrome.webview;

const listeners = new Set();

if (inWebView) {
  window.chrome.webview.addEventListener("message", (e) => {
    let msg;
    try {
      msg = typeof e.data === "string" ? JSON.parse(e.data) : e.data;
    } catch {
      return;
    }
    for (const l of listeners) l(msg);
  });
}

export function onHostMessage(fn) {
  listeners.add(fn);
  return () => listeners.delete(fn);
}

export function send(type, payload = {}) {
  const msg = { type, ...payload };
  if (inWebView) {
    window.chrome.webview.postMessage(msg);
  } else {
    console.log("[bridge]", JSON.stringify(msg));
  }
}

export function isWebView() {
  return inWebView;
}