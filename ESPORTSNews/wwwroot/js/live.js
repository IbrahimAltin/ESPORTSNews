// ESPORTSNews canlı güncelleme istemcisi (Faz 4).
// Sunucu her veri turundan sonra "liveUpdated" gönderir; sayfalar "es:live" olayını dinleyip kendini yeniler.
// Giriş yapmış kullanıcılar favori takımlarının maçları için "notification" alır.
(function () {
    if (!window.signalR) return;

    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

    function toast(n) {
        const box = document.getElementById('es-toasts');
        if (!box) return;
        const el = document.createElement('a');
        el.className = 'es-toast';
        el.href = n.id ? `${window.ES?.base || ''}/Notifications/Open/${encodeURIComponent(n.id)}` : (n.url || '#');
        el.innerHTML = `<strong>${esc(n.title)}</strong>${n.body ? `<span>${esc(n.body)}</span>` : ''}`;
        box.appendChild(el);
        setTimeout(() => el.classList.add('show'), 20);
        setTimeout(() => { el.classList.remove('show'); setTimeout(() => el.remove(), 400); }, 9000);
    }

    function setBell(count) {
        const el = document.getElementById('es-bell-count');
        if (!el) return;
        el.textContent = count > 99 ? '99+' : String(count);
        el.hidden = !count;
    }

    // Aynı anda gelen birden fazla güncellemeyi tek yenilemeye indir.
    let pending = null;
    function liveUpdated(info) {
        clearTimeout(pending);
        pending = setTimeout(() => window.dispatchEvent(new CustomEvent('es:live', { detail: info || {} })), 400);
    }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/live')
        .withAutomaticReconnect([0, 2000, 10000, 30000, 60000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    connection.on('liveUpdated', liveUpdated);
    connection.on('notification', n => { toast(n); setBell(n.unread); });
    // Arena turnuva/maç değişti (Faz 10c): ilgili sayfa "es:arena" olayını dinler.
    connection.on('arenaUpdated', a => { window.dispatchEvent(new CustomEvent('es:arena', { detail: a || {} })); });

    let readyResolve;
    const ready = new Promise(r => { readyResolve = r; });
    connection.onreconnected(() => liveUpdated({ source: 'reconnect' }));

    async function start() {
        try {
            await connection.start();
            document.documentElement.dataset.live = 'on';
            readyResolve();
        } catch {
            setTimeout(start, 15000);
        }
    }
    start();

    window.esLive = { connection, toast, ready };
})();
