// Court Diary browser helpers, called from Blazor components through JS interop.
// No inline scripts anywhere: the Content-Security-Policy allows script-src 'self' only.
(() => {
  "use strict";

  const safeStorage = {
    get(k) { try { return localStorage.getItem(k); } catch { return null; } },
    set(k, v) { try { localStorage.setItem(k, v); } catch { /* private mode or full */ } },
    remove(k) { try { localStorage.removeItem(k); } catch { } }
  };

  // ---- Sounds: browsers only allow audio after the user has interacted with the page.
  let audioUnlocked = false;
  const audioCache = {};
  const unlock = () => { audioUnlocked = true; };
  ["pointerdown", "keydown", "touchstart"].forEach(e => document.addEventListener(e, unlock, { once: true, capture: true }));

  function urlBase64ToUint8Array(base64String) {
    const padding = "=".repeat((4 - base64String.length % 4) % 4);
    const base64 = (base64String + padding).replace(/-/g, "+").replace(/_/g, "/");
    const raw = atob(base64);
    return Uint8Array.from([...raw].map(c => c.charCodeAt(0)));
  }
  const b64 = buf => btoa(String.fromCharCode(...new Uint8Array(buf))).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");

  async function swRegistration() {
    if (!("serviceWorker" in navigator)) return null;
    return (await navigator.serviceWorker.getRegistration("/")) || navigator.serviceWorker.register("/service-worker.js", { scope: "/" });
  }

  window.cd = {
    // CSV export without a download endpoint: the component streams bytes over the circuit.
    async download(fileName, contentType, streamRef) {
      const buffer = await streamRef.arrayBuffer();
      const url = URL.createObjectURL(new Blob([buffer], { type: contentType }));
      const a = Object.assign(document.createElement("a"), { href: url, download: fileName });
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 10000);
    },

    draft: {
      save: (key, value) => safeStorage.set("cd-draft:" + key, value),
      load: key => safeStorage.get("cd-draft:" + key),
      clear: key => safeStorage.remove("cd-draft:" + key)
    },

    focus(selector) { const el = document.querySelector(selector); if (el) { el.focus(); if (el.select) el.select(); } },
    confirm: message => window.confirm(message),

    sound: {
      play(name) {
        if (!name || name === "none" || !audioUnlocked) return false;
        const a = audioCache[name] || (audioCache[name] = new Audio("/sounds/" + name + ".wav"));
        a.currentTime = 0;
        a.play().catch(() => { });
        return true;
      }
    },

    push: {
      supported: () => "serviceWorker" in navigator && "PushManager" in window && "Notification" in window,
      permission: () => ("Notification" in window) ? Notification.permission : "unsupported",
      isStandalone: () => window.matchMedia("(display-mode: standalone)").matches || navigator.standalone === true,
      isIos: () => /iPad|iPhone|iPod/.test(navigator.userAgent) || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1),
      async current() {
        const reg = await swRegistration();
        const sub = reg && await reg.pushManager.getSubscription();
        return sub ? sub.endpoint : null;
      },
      // Must run from a user tap: iOS only shows the permission prompt in response to a user action.
      async subscribe(publicKey) {
        if (!window.cd.push.supported()) return { error: "unsupported" };
        const permission = await Notification.requestPermission();
        if (permission !== "granted") return { error: permission };
        const reg = await swRegistration();
        await navigator.serviceWorker.ready;
        let sub = await reg.pushManager.getSubscription();
        if (!sub) sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: urlBase64ToUint8Array(publicKey) });
        return { endpoint: sub.endpoint, p256dh: b64(sub.getKey("p256dh")), auth: b64(sub.getKey("auth")), userAgent: navigator.userAgent };
      },
      async unsubscribe() {
        const reg = await swRegistration();
        const sub = reg && await reg.pushManager.getSubscription();
        if (!sub) return null;
        const endpoint = sub.endpoint;
        await sub.unsubscribe();
        return endpoint;
      }
    }
  };

  // ---- Keyboard shortcuts (desktop): N = new case, / = search, Ctrl+S = save in an open dialog.
  document.addEventListener("keydown", e => {
    const t = e.target;
    const typing = t && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName));
    if ((e.ctrlKey || e.metaKey) && !e.altKey && e.key.toLowerCase() === "s") {
      const btn = document.querySelector("[data-ctrl-s]:not([disabled])");
      if (btn) { e.preventDefault(); btn.click(); }
      return;
    }
    if (typing || e.ctrlKey || e.metaKey || e.altKey) return;
    if (document.querySelector(".cd-modal-backdrop")) return;
    if (e.key === "/") {
      const s = document.getElementById("cd-search-input");
      if (s && s.offsetParent !== null) { e.preventDefault(); s.focus(); }
    } else if (e.key === "n" || e.key === "N") {
      if (window.Blazor && document.querySelector(".cd-main")) { e.preventDefault(); window.Blazor.navigateTo("/cases/new"); }
    }
  });

  // ---- Print buttons on the static print page.
  document.addEventListener("click", e => {
    const p = e.target.closest && e.target.closest("[data-print]");
    if (p) { e.preventDefault(); window.print(); }
  });

  // Register the service worker early so the app is installable (PWA).
  if ("serviceWorker" in navigator && window.isSecureContext) {
    window.addEventListener("load", () => navigator.serviceWorker.register("/service-worker.js", { scope: "/" }).catch(() => { }));
  }
})();
