// Arena canlı güncelleme (Faz 10c). Sayfada [data-arena-watch] varsa SignalR grubuna katılır; değişiklik haberi
// gelince sayfayı arka planda yeniden alır ve [data-arena-live] bölümlerini değiştirir. Geri sayımlar [data-deadline].
(function () {
    const root = document.querySelector('[data-arena-watch]');
    if (!root) return;
    const tId = +root.dataset.t || 0, mId = +root.dataset.m || 0;

    function fmt(ms) {
        const s = Math.max(0, Math.floor(ms / 1000));
        const m = Math.floor(s / 60), r = s % 60;
        return m + ':' + String(r).padStart(2, '0');
    }

    let zeroTimer = null;
    function tick() {
        document.querySelectorAll('[data-deadline]').forEach(el => {
            const left = new Date(el.dataset.deadline).getTime() - Date.now();
            el.textContent = fmt(left);
            el.classList.toggle('urgent', left < 15000);
            // Süre dolunca sunucu birkaç saniye içinde işler; ardından sayfayı tazele.
            if (left <= 0 && !zeroTimer) zeroTimer = setTimeout(() => { zeroTimer = null; refresh(); }, 5000);
        });
    }
    setInterval(tick, 1000);
    tick();

    // Kullanıcı bir alana yazıyorsa ya da dosya seçtiyse o bölümü değiştirme (yazdığı kaybolmasın).
    function busy(region) {
        const a = document.activeElement;
        if (a && region.contains(a) && /^(INPUT|TEXTAREA|SELECT)$/.test(a.tagName) && a.type !== 'submit') return true;
        return [...region.querySelectorAll('input, textarea')].some(i =>
            (i.type === 'file' && i.files && i.files.length) ||
            (i.type !== 'hidden' && i.type !== 'file' && i.type !== 'checkbox' && i.value !== i.defaultValue));
    }

    let pending = null, running = false;
    async function refresh() {
        if (running) { pending = setTimeout(refresh, 800); return; }
        running = true;
        try {
            const res = await fetch(location.href, { credentials: 'same-origin', headers: { 'X-Arena-Live': '1' } });
            if (!res.ok) return;
            const doc = new DOMParser().parseFromString(await res.text(), 'text/html');
            document.querySelectorAll('[data-arena-live]').forEach(el => {
                const fresh = doc.getElementById(el.id);
                if (!fresh) return;
                if (busy(el)) { el.dataset.stale = '1'; return; }
                if (fresh.innerHTML !== el.innerHTML) {
                    el.innerHTML = fresh.innerHTML;
                    el.classList.remove('ar-flash'); void el.offsetWidth; el.classList.add('ar-flash');
                }
                delete el.dataset.stale;
            });
            tick();
        } catch { /* bağlantı yoksa sonraki haberde */ }
        finally { running = false; }
    }
    function schedule() { clearTimeout(pending); pending = setTimeout(refresh, 300); }

    // Kullanıcı formdan çıkınca bekleyen yenilemeyi uygula.
    document.addEventListener('focusout', () => setTimeout(() => {
        if (document.querySelector('[data-arena-live][data-stale]')) schedule();
    }, 200));

    window.addEventListener('es:arena', e => {
        const d = e.detail || {};
        if ((tId && d.t === tId) || (mId && d.m === mId)) schedule();
    });

    const live = window.esLive;
    if (live) {
        const join = () => live.connection.invoke('WatchArena', tId, mId).catch(() => setTimeout(join, 5000));
        live.ready.then(join);
        live.connection.onreconnected(() => { join(); schedule(); });
    } else {
        // SignalR yoksa yavaş yoklama.
        setInterval(refresh, 20000);
    }
})();
