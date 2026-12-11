// ESPORTSNews hareket katmanı (Faz 6). Bağımlılık yok.
// - Kartlar ekrana girince sırayla belirir (sonradan JS ile eklenen kartlar dahil).
// - data-countup="1234" olan sayılar artarak gelir; EsMotion.countTo ile de kullanılabilir.
// - data-flash-key / data-flash-value taşıyan öğelerde değer değişince kısa bir vurgu yapılır (canlı skor).
// - İç bağlantıya tıklanınca üstte ince bir yükleme çubuğu görünür.
(function () {
    const root = document.documentElement;
    const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    const nf = new Intl.NumberFormat((window.ES?.locale || 'tr-TR'));

    const REVEAL = [
        '.game-card', '.team-card', '.nw-card', '.es-stream-card', '.home-match', '.home-stat',
        '.cm-post', '.ct-card', '.es-result', '.es-match', '.es-section > .es-subheading'
    ].join(',');

    // ---------- Sayaçlar ----------
    function countTo(el, target, format) {
        const fmt = format || (n => nf.format(n));
        target = Math.round(Number(target) || 0);
        const from = Number(el.dataset.countCurrent || 0);
        el.dataset.countCurrent = target;
        if (reduced || from === target) { el.textContent = fmt(target); return; }
        const start = performance.now(), dur = Math.min(1200, 400 + Math.abs(target - from) * 8);
        function step(now) {
            const t = Math.min(1, (now - start) / dur);
            const e = 1 - Math.pow(1 - t, 3);
            el.textContent = fmt(Math.round(from + (target - from) * e));
            if (t < 1) requestAnimationFrame(step);
        }
        requestAnimationFrame(step);
    }

    // ---------- Canlı değer vurgusu ----------
    const seen = new Map();
    function checkFlash(el) {
        const key = el.dataset.flashKey, val = el.dataset.flashValue;
        if (!key) return;
        const prev = seen.get(key);
        seen.set(key, val);
        if (prev !== undefined && prev !== val && !reduced) {
            el.classList.remove('es-flash');
            void el.offsetWidth;
            el.classList.add('es-flash');
        }
    }

    // ---------- Belirme ----------
    const io = !reduced && 'IntersectionObserver' in window
        ? new IntersectionObserver(entries => {
            let i = 0;
            for (const e of entries) {
                if (!e.isIntersecting) continue;
                const el = e.target;
                io.unobserve(el);
                el.style.setProperty('--es-i', Math.min(i++, 8));
                el.classList.add('is-in');
                setTimeout(() => el.classList.add('is-done'), 900);
            }
        }, { rootMargin: '0px 0px -40px 0px', threshold: 0.05 })
        : null;

    function prepare(scope) {
        if (scope.nodeType !== 1) return;
        const els = scope.matches?.(REVEAL) ? [scope] : [];
        els.push(...scope.querySelectorAll(REVEAL));
        for (const el of els) {
            if (!io || el.classList.contains('es-reveal') || el.parentElement?.closest(REVEAL)) continue;
            // Canlı yenilemede yeniden çizilen aynı maç tekrar belirmez, sadece değişirse vurgulanır.
            const key = el.dataset.flashKey || el.querySelector('[data-flash-key]')?.dataset.flashKey;
            if (key && seen.has(key)) continue;
            el.classList.add('es-reveal');
            io.observe(el);
        }
        if (scope.dataset?.flashKey) checkFlash(scope);
        scope.querySelectorAll('[data-flash-key]').forEach(checkFlash);
        scope.querySelectorAll('[data-countup]').forEach(el => countTo(el, el.dataset.countup));
    }

    if (!reduced) root.classList.add('es-motion');

    function init() {
        prepare(document.body);
        new MutationObserver(list => {
            for (const m of list) m.addedNodes.forEach(prepare);
        }).observe(document.body, { childList: true, subtree: true });

        // ---------- Yükleme çubuğu ----------
        const bar = document.createElement('div');
        bar.id = 'es-progress';
        document.body.appendChild(bar);
        document.addEventListener('click', e => {
            const a = e.target.closest?.('a[href]');
            if (!a || e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
            if (a.target && a.target !== '_self') return;
            if (a.hasAttribute('download')) return;
            const url = new URL(a.href, location.href);
            if (url.origin !== location.origin || (url.pathname === location.pathname && url.search === location.search)) return;
            bar.classList.add('run');
        });
        document.addEventListener('submit', e => { if (!e.defaultPrevented) bar.classList.add('run'); });
        window.addEventListener('pageshow', () => bar.classList.remove('run'));
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();

    window.EsMotion = { countTo, reduced };
})();
