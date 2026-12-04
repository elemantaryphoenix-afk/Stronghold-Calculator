// Small browser helpers for the Blazor app: localStorage, clipboard, map pan/zoom.
window.stInterop = {
    storageAvailable() {
        try {
            const k = "strongholdtracker.__test";
            localStorage.setItem(k, "1");
            localStorage.removeItem(k);
            return true;
        } catch { return false; }
    },
    loadAll(prefix) {
        const result = [];
        try {
            for (let i = 0; i < localStorage.length; i++) {
                const key = localStorage.key(i);
                if (key && key.startsWith(prefix)) result.push(localStorage.getItem(key));
            }
        } catch { /* storage unavailable */ }
        return result;
    },
    save(key, json) {
        try { localStorage.setItem(key, json); return true; } catch { return false; }
    },
    remove(key) {
        try { localStorage.removeItem(key); } catch { /* ignore */ }
    },
    async copy(text) {
        try {
            await navigator.clipboard.writeText(text);
            return true;
        } catch {
            // Fallback for browsers or frames without the async clipboard API.
            try {
                const ta = document.createElement("textarea");
                ta.value = text;
                ta.style.position = "fixed";
                ta.style.opacity = "0";
                document.body.appendChild(ta);
                ta.select();
                const ok = document.execCommand("copy");
                ta.remove();
                return ok;
            } catch { return false; }
        }
    },

    // Map: wheel zoom around the cursor, drag to pan, double-click to reset.
    // The view (center in blocks, blocks per pixel) lives here; .NET only draws it.
    initMap(el, dotnet) {
        const view = { cx: 0, cz: 0, bpp: 0, w: 0, h: 0 };
        const FIT_RADIUS = 25500, MIN_BPP = 0.5, MAX_BPP = 500;
        let pending = false, drag = null;

        const push = () => {
            if (pending) return;
            pending = true;
            requestAnimationFrame(() => {
                pending = false;
                dotnet.invokeMethod("SetView", view.cx, view.cz, view.bpp, view.w, view.h);
            });
        };
        const fit = () => {
            view.cx = 0; view.cz = 0;
            view.bpp = (2 * FIT_RADIUS) / Math.max(1, Math.min(view.w, view.h));
            push();
        };
        const resize = () => {
            const r = el.getBoundingClientRect();
            const first = view.bpp === 0;
            view.w = r.width; view.h = r.height;
            if (first && view.w > 0 && view.h > 0) fit(); else push();
        };
        const toWorld = (clientX, clientY) => {
            const r = el.getBoundingClientRect();
            return {
                x: view.cx + (clientX - r.left - view.w / 2) * view.bpp,
                z: view.cz + (clientY - r.top - view.h / 2) * view.bpp,
            };
        };

        el.addEventListener("wheel", (e) => {
            e.preventDefault();
            const before = toWorld(e.clientX, e.clientY);
            const factor = e.deltaY < 0 ? 1 / 1.2 : 1.2;
            view.bpp = Math.min(MAX_BPP, Math.max(MIN_BPP, view.bpp * factor));
            const after = toWorld(e.clientX, e.clientY);
            view.cx += before.x - after.x;
            view.cz += before.z - after.z;
            push();
        }, { passive: false });

        el.addEventListener("pointerdown", (e) => {
            if (e.button !== 0 || e.target.closest(".map-tools")) return;
            drag = { x: e.clientX, y: e.clientY, cx: view.cx, cz: view.cz };
            el.setPointerCapture(e.pointerId);
            el.classList.add("dragging");
        });
        el.addEventListener("pointermove", (e) => {
            if (!drag) return;
            view.cx = drag.cx - (e.clientX - drag.x) * view.bpp;
            view.cz = drag.cz - (e.clientY - drag.y) * view.bpp;
            push();
        });
        const end = () => { drag = null; el.classList.remove("dragging"); };
        el.addEventListener("pointerup", end);
        el.addEventListener("pointercancel", end);
        el.addEventListener("dblclick", (e) => { if (!e.target.closest(".map-tools")) fit(); });

        const zoomBy = (factor) => {
            view.bpp = Math.min(MAX_BPP, Math.max(MIN_BPP, view.bpp * factor));
            push();
        };
        el.__stMap = { fit, zoomBy };

        new ResizeObserver(resize).observe(el);
        resize();
    },
    mapCommand(el, command) {
        if (!el || !el.__stMap) return;
        if (command === "fit") el.__stMap.fit();
        if (command === "in") el.__stMap.zoomBy(1 / 1.4);
        if (command === "out") el.__stMap.zoomBy(1.4);
    },
};
