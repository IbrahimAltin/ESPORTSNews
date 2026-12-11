// Sol kenar çubuğu (Faz 9b): aç/kapa, mobil çekmece, etkin bağlantı ve canlı veriyle yenileme.
(function () {
    'use strict';
    const root = document.documentElement;
    const sidebar = document.getElementById('es-sidebar');
    if (!sidebar) return;
    const backdrop = document.querySelector('.es-sb-backdrop');
    const opener = document.querySelector('[data-sidebar-drawer]');
    const mobile = window.matchMedia('(max-width: 991.98px)');
    const header = document.querySelector('.es-header');

    function syncHeaderHeight() {
        if (header) root.style.setProperty('--es-header-h', header.offsetHeight + 'px');
    }

    function setDrawer(open) {
        root.classList.toggle('sb-drawer', open);
        if (backdrop) backdrop.hidden = !open;
        if (opener) opener.setAttribute('aria-expanded', open ? 'true' : 'false');
        updateToggle();
    }

    function updateToggle() {
        const btn = sidebar.querySelector('[data-sidebar-toggle]');
        if (!btn) return;
        const label = btn.querySelector('.sb-label');
        if (mobile.matches) {
            btn.setAttribute('aria-label', esT('Kenar menüsünü kapat'));
            if (label) label.textContent = esT('Kapat');
            return;
        }
        const mini = root.dataset.sidebar === 'mini';
        btn.setAttribute('aria-expanded', mini ? 'false' : 'true');
        btn.setAttribute('aria-label', mini ? esT('Kenar çubuğunu genişlet') : esT('Kenar çubuğunu daralt'));
        if (label) label.textContent = esT('Daralt');
    }

    function toggle() {
        if (mobile.matches) { setDrawer(false); return; }
        const next = root.dataset.sidebar === 'mini' ? 'open' : 'mini';
        root.dataset.sidebar = next;
        try { localStorage.setItem('es-sidebar', next); } catch (e) { /* gizli mod */ }
        updateToggle();
    }

    function markActive() {
        const path = location.pathname.toLowerCase();
        sidebar.querySelectorAll('.sb-head, .sb-item').forEach(a => {
            const href = (a.getAttribute('href') || '').split('?')[0].toLowerCase();
            const on = href && href !== '/' && (a.classList.contains('sb-head')
                ? path === href || path.startsWith(href + '/')
                : path === href);
            a.classList.toggle('active', on);
            if (on && a.classList.contains('sb-item')) a.setAttribute('aria-current', 'page');
        });
    }

    sidebar.addEventListener('click', e => {
        if (e.target.closest('[data-sidebar-toggle]')) { toggle(); return; }
        if (mobile.matches && e.target.closest('a')) setDrawer(false);
    });
    if (opener) opener.addEventListener('click', () => setDrawer(!root.classList.contains('sb-drawer')));
    if (backdrop) backdrop.addEventListener('click', () => setDrawer(false));
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && root.classList.contains('sb-drawer')) setDrawer(false); });
    mobile.addEventListener('change', () => { setDrawer(false); syncHeaderHeight(); });
    window.addEventListener('resize', syncHeaderHeight);

    // Canlı veri değişince yalnızca kenar çubuğunun içeriğini yenile (en fazla 20 sn'de bir).
    let last = 0, timer = null, busy = false;
    async function refresh() {
        if (busy || document.hidden) return;
        busy = true; last = Date.now();
        try {
            const res = await fetch((window.ES?.base || '') + '/Sidebar', { headers: { 'Accept': 'text/html' }, cache: 'no-store' });
            if (!res.ok) return;
            const html = await res.text();
            const tpl = document.createElement('template');
            tpl.innerHTML = html.trim();
            const fresh = tpl.content.querySelector('[data-sidebar-content]');
            const old = sidebar.querySelector('[data-sidebar-content]');
            if (!fresh || !old) return;
            const scroll = sidebar.scrollTop;
            // Skor değişen maçları vurgula (motion.js'teki data-flash-key ile aynı mantık).
            const before = {};
            old.querySelectorAll('[data-flash-key]').forEach(el => before[el.dataset.flashKey] = el.dataset.flashValue);
            old.replaceWith(fresh);
            sidebar.scrollTop = scroll;
            fresh.querySelectorAll('[data-flash-key]').forEach(el => {
                const prev = before[el.dataset.flashKey];
                if (prev !== undefined && prev !== el.dataset.flashValue) el.classList.add('es-flash');
            });
            markActive();
            updateToggle();
        } catch (e) { /* ağ hatası: bir sonraki olayda tekrar dener */ }
        finally { busy = false; }
    }
    function schedule() {
        clearTimeout(timer);
        const wait = Math.max(0, 20000 - (Date.now() - last));
        timer = setTimeout(refresh, wait);
    }
    window.addEventListener('es:live', schedule);
    setInterval(schedule, 120000); // SignalR bağlantısı yoksa bile ara sıra tazele
    last = Date.now();

    syncHeaderHeight();
    markActive();
    updateToggle();
})();
