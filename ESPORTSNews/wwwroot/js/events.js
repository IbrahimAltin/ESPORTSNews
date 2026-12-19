// Faz 11a-5: etkinlik kartlarındaki geri sayımlar ([data-countdown]). Quiz sayfası kendi geri sayımını yönetir.
(function () {
    if (window.__esCountdown) return;
    window.__esCountdown = true;
    const esT = window.esT || ((k, ...a) => k.replace(/\{(\d+)\}/g, (_, i) => a[+i]));
    function fmt(ms) {
        const s = Math.max(0, Math.floor(ms / 1000));
        const d = Math.floor(s / 86400), h = Math.floor(s % 86400 / 3600), m = Math.floor(s % 3600 / 60), r = s % 60;
        if (d > 0) return esT('{0} gün {1} sa', d, h);
        if (h > 0) return esT('{0} sa {1} dk', h, m);
        return m + ':' + String(r).padStart(2, '0');
    }
    function tick() {
        document.querySelectorAll('[data-countdown]').forEach(el => {
            const left = new Date(el.dataset.countdown).getTime() - Date.now();
            el.textContent = left > 0 ? fmt(left) : esT('Şimdi');
        });
    }
    window.esCountdown = tick;
    tick();
    setInterval(tick, 1000);
})();
