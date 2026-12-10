// PWA kaydı ve anlık bildirim aboneliği (Faz 9).
(function () {
    if (!('serviceWorker' in navigator)) return;
    window.addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => { }));

    const supported = () => 'PushManager' in window && 'Notification' in window;
    const token = () => document.querySelector('input[name=__RequestVerificationToken]')?.value
        || document.querySelector('meta[name=es-antiforgery]')?.content || '';

    function keyToBytes(base64) {
        const pad = '='.repeat((4 - base64.length % 4) % 4);
        const raw = atob((base64 + pad).replace(/-/g, '+').replace(/_/g, '/'));
        return Uint8Array.from(raw, c => c.charCodeAt(0));
    }

    async function post(url, sub) {
        const res = await fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token() },
            body: JSON.stringify(sub)
        });
        if (!res.ok) throw new Error('HTTP ' + res.status);
    }

    async function state() {
        if (!supported()) return 'unsupported';
        if (Notification.permission === 'denied') return 'denied';
        const reg = await navigator.serviceWorker.ready;
        return (await reg.pushManager.getSubscription()) ? 'on' : 'off';
    }

    async function enable() {
        const permission = await Notification.requestPermission();
        if (permission !== 'granted') return state();
        const reg = await navigator.serviceWorker.ready;
        const { publicKey } = await (await fetch('/Push/PublicKey')).json();
        const sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyToBytes(publicKey) });
        await post('/Push/Subscribe', sub.toJSON());
        return 'on';
    }

    async function disable() {
        const reg = await navigator.serviceWorker.ready;
        const sub = await reg.pushManager.getSubscription();
        if (sub) {
            await post('/Push/Unsubscribe', sub.toJSON()).catch(() => { });
            await sub.unsubscribe();
        }
        return 'off';
    }

    // data-push-toggle düğmesi: duruma göre metin değişir.
    const LABELS = {
        unsupported: 'Bu tarayıcı anlık bildirimi desteklemiyor', denied: 'Bildirim izni tarayıcıda kapalı',
        on: '🔔 Telefon bildirimleri açık (kapat)', off: '🔔 Telefona bildirim al'
    };
    async function bind(btn) {
        const render = s => { btn.textContent = LABELS[s]; btn.disabled = s === 'unsupported' || s === 'denied'; btn.dataset.state = s; };
        render(await state().catch(() => 'unsupported'));
        btn.addEventListener('click', async () => {
            btn.disabled = true;
            try { render(btn.dataset.state === 'on' ? await disable() : await enable()); }
            catch { render(await state().catch(() => 'unsupported')); }
        });
    }
    // "Uygulamayı yükle" düğmesi (destekleyen tarayıcılarda).
    let installEvent = null;
    window.addEventListener('beforeinstallprompt', e => {
        e.preventDefault();
        installEvent = e;
        document.querySelectorAll('[data-pwa-install]').forEach(b => b.hidden = false);
    });
    document.addEventListener('click', async e => {
        const b = e.target.closest?.('[data-pwa-install]');
        if (!b || !installEvent) return;
        installEvent.prompt();
        await installEvent.userChoice.catch(() => { });
        installEvent = null;
        b.hidden = true;
    });

    const init = () => document.querySelectorAll('[data-push-toggle]').forEach(bind);
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init); else init();
})();
