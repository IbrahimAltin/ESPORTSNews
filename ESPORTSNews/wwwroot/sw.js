// ESPORTSNews service worker (Faz 9): uygulama olarak yükleme, çevrimdışı sayfa ve anlık bildirimler.
// Canlı veri (API, SignalR) asla önbelleğe alınmaz; yalnızca statik dosyalar ve çevrimdışı sayfa.
const VERSION = 'esn-v1';
const STATIC = ['/offline.html', '/images/pwa/icon-192.png', '/css/theme.css', '/css/esports.css', '/css/motion.css'];

self.addEventListener('install', e => {
    e.waitUntil(caches.open(VERSION).then(c => c.addAll(STATIC)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', e => {
    e.waitUntil(caches.keys()
        .then(keys => Promise.all(keys.filter(k => k !== VERSION).map(k => caches.delete(k))))
        .then(() => self.clients.claim()));
});

self.addEventListener('fetch', e => {
    const req = e.request;
    if (req.method !== 'GET') return;
    const url = new URL(req.url);
    if (url.origin !== location.origin) return;
    if (url.pathname.startsWith('/api/') || url.pathname.startsWith('/hubs/')) return;

    // Sayfalar: önce ağ, bağlantı yoksa çevrimdışı sayfası.
    if (req.mode === 'navigate') {
        e.respondWith(fetch(req).catch(() => caches.match('/offline.html')));
        return;
    }
    // Statik dosyalar (css/js/görsel): önbellekten hızlı, arkada güncelle.
    if (/\.(css|js|png|jpg|jpeg|webp|svg|ico|woff2?)$/.test(url.pathname)) {
        e.respondWith(caches.open(VERSION).then(async cache => {
            const cached = await cache.match(req);
            const network = fetch(req).then(res => {
                if (res.ok) cache.put(req, res.clone());
                return res;
            }).catch(() => cached);
            return cached || network;
        }));
    }
});

self.addEventListener('push', e => {
    let data = {};
    try { data = e.data ? e.data.json() : {}; } catch { data = { title: e.data?.text() }; }
    const title = data.title || 'ESPORTSNews';
    e.waitUntil(self.registration.showNotification(title, {
        body: data.body || '',
        icon: '/images/pwa/icon-192.png',
        badge: '/images/pwa/icon-192.png',
        tag: data.tag || undefined,
        data: { url: data.url || '/Notifications' },
        lang: 'tr'
    }));
});

self.addEventListener('notificationclick', e => {
    e.notification.close();
    const target = new URL(e.notification.data?.url || '/', self.location.origin).href;
    e.waitUntil(self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then(list => {
        for (const c of list) {
            if (c.url.startsWith(self.location.origin) && 'focus' in c) { c.navigate(target); return c.focus(); }
        }
        return self.clients.openWindow(target);
    }));
});
