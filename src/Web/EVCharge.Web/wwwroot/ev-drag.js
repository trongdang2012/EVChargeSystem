window.evChargeDrag = (() => {
    function toSvgPoint(svg, clientX, clientY) {
        const pt = svg.createSVGPoint();
        pt.x = clientX;
        pt.y = clientY;
        const ctm = svg.getScreenCTM();
        if (!ctm) return { x: 165, y: 124 };
        const p = pt.matrixTransform(ctm.inverse());
        return {
            x: Math.max(40, Math.min(840, p.x)),
            y: Math.max(25, Math.min(225, p.y))
        };
    }

    function init(svgId, dotNetRef) {
        const svg = document.getElementById(svgId);
        if (!svg || svg.dataset.dragBound === "1") return;
        svg.dataset.dragBound = "1";

        let mode = null; // "plug" | "unplug"
        let activePointerId = null;

        const PORT_X = 369;
        const PORT_Y = 122;
        const ANCHOR_X = 144;
        const ANCHOR_Y = 168;

        const getEl = (id) => document.getElementById(id);

        function updateDragVisual(x, y) {
            const layer = getEl("ev-drag-layer");
            const cable = getEl("ev-drag-cable");
            const cableBg = getEl("ev-drag-cable-bg");
            const gun = getEl("ev-drag-gun");
            const target = getEl("ev-port-target");
            const holsterTarget = getEl("ev-holster-target");

            if (!layer || !cable || !cableBg || !gun) return;

            layer.style.display = "block";
            const ctrl1X = ANCHOR_X + (x - ANCHOR_X) * 0.35;
            const ctrl1Y = Math.max(ANCHOR_Y + 45, y + 55);
            const ctrl2X = ANCHOR_X + (x - ANCHOR_X) * 0.72;
            const ctrl2Y = Math.max(205, y + 65);
            const d = `M ${ANCHOR_X} ${ANCHOR_Y} C ${ctrl1X.toFixed(1)} ${ctrl1Y.toFixed(1)}, ${ctrl2X.toFixed(1)} ${ctrl2Y.toFixed(1)}, ${(x - 10).toFixed(1)} ${y.toFixed(1)}`;

            cableBg.setAttribute("d", d);
            cable.setAttribute("d", d);
            gun.setAttribute("transform", `translate(${(x - 16).toFixed(1)}, ${(y - 7).toFixed(1)})`);

            const distToPort = Math.hypot(x - PORT_X, y - PORT_Y);
            if (mode === "plug" && target) {
                target.style.display = "block";
                const near = distToPort <= 58;
                target.setAttribute("stroke", near ? "#00E5B4" : "#38BDF8");
                target.setAttribute("r", near ? "24" : "19");
                target.setAttribute("fill", near ? "rgba(0,229,180,0.22)" : "rgba(56,189,248,0.12)");
            }

            if (mode === "unplug" && holsterTarget) {
                holsterTarget.style.display = "block";
                const nearHolster = x <= 250;
                holsterTarget.setAttribute("stroke", nearHolster ? "#00E5B4" : "#94A3B8");
            }
        }

        function resetVisual() {
            const layer = getEl("ev-drag-layer");
            const target = getEl("ev-port-target");
            const holsterTarget = getEl("ev-holster-target");
            const idleGun = getEl("ev-gun-holster");
            const pluggedGun = getEl("ev-gun-plugged");

            if (layer) layer.style.display = "none";
            if (target) target.style.display = "none";
            if (holsterTarget) holsterTarget.style.display = "none";
            if (idleGun) idleGun.style.opacity = "1";
            if (pluggedGun) pluggedGun.style.opacity = "1";

            mode = null;
            activePointerId = null;
        }

        svg.addEventListener("pointerdown", (e) => {
            const isPlugged = svg.dataset.plugged === "1";
            const isLocked = svg.dataset.locked === "1";
            const isFaulted = svg.dataset.faulted === "1";

            const holsterHit = e.target.closest("#ev-gun-holster");
            const pluggedHit = e.target.closest("#ev-gun-plugged");

            if (!isPlugged && holsterHit) {
                if (isFaulted) return;
                mode = "plug";
                activePointerId = e.pointerId;
                svg.setPointerCapture(e.pointerId);
                holsterHit.style.opacity = "0.2";
                const p = toSvgPoint(svg, e.clientX, e.clientY);
                updateDragVisual(p.x, p.y);
                e.preventDefault();
            } else if (isPlugged && pluggedHit && !isLocked) {
                mode = "unplug";
                activePointerId = e.pointerId;
                svg.setPointerCapture(e.pointerId);
                pluggedHit.style.opacity = "0.2";
                const p = toSvgPoint(svg, e.clientX, e.clientY);
                updateDragVisual(p.x, p.y);
                e.preventDefault();
            }
        });

        svg.addEventListener("pointermove", (e) => {
            if (!mode || e.pointerId !== activePointerId) return;
            const p = toSvgPoint(svg, e.clientX, e.clientY);
            updateDragVisual(p.x, p.y);
        });

        svg.addEventListener("pointerup", (e) => {
            if (!mode || e.pointerId !== activePointerId) return;
            const p = toSvgPoint(svg, e.clientX, e.clientY);
            const curMode = mode;
            try { svg.releasePointerCapture(e.pointerId); } catch {}
            resetVisual();

            if (curMode === "plug") {
                const dist = Math.hypot(p.x - PORT_X, p.y - PORT_Y);
                if (dist <= 62) {
                    dotNetRef.invokeMethodAsync("OnGunPluggedByDragAsync");
                }
            } else if (curMode === "unplug") {
                if (p.x <= 255) {
                    dotNetRef.invokeMethodAsync("OnGunUnpluggedByDragAsync");
                }
            }
        });

        svg.addEventListener("pointercancel", () => {
            if (mode) resetVisual();
        });
    }

    return { init };
})();

window.evDownloadCsv = (filename, csvContent) => {
    const blob = new Blob(["\uFEFF" + csvContent], { type: "text/csv;charset=utf-8;" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
};
