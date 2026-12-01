// Browser helpers called from the Blazor components.
(() => {
  "use strict";

  const safeStorage = {
    get(k) { try { return localStorage.getItem(k); } catch { return null; } },
    set(k, v) { try { localStorage.setItem(k, v); } catch { /* private mode or full */ } },
    remove(k) { try { localStorage.removeItem(k); } catch { } }
  };

  // Browsers only play sound after the user has clicked or typed on the page.
  let audioUnlocked = false;
  const audioCache = {};
  const unlock = () => { audioUnlocked = true; };
  ["pointerdown", "keydown", "touchstart"].forEach(e => document.addEventListener(e, unlock, { once: true, capture: true }));

  window.cd = {
    // Turns the bytes sent from Blazor into a file download.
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
    }
  };

  // Keyboard shortcuts: N = new case, / = search, Ctrl+S = save in an open dialog.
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

  // Print button on the print page.
  document.addEventListener("click", e => {
    const p = e.target.closest && e.target.closest("[data-print]");
    if (p) { e.preventDefault(); window.print(); }
  });

})();
