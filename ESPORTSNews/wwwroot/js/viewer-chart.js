// İzleyici grafiği (Faz 4): bağımlılıksız SVG çizgi grafik.
// Kullanım: EsViewerChart.render(element, history, { title })
//   history: [{ capturedAt, total, byPlatform: { Twitch: n, Kick: n } }]
(function () {
    // Renkler koyu yüzeyde (#18181c) renk körlüğü ve kontrast kontrolünden geçirildi.
    const SERIES = [
        { key: 'Twitch', name: 'Twitch', color: '#9146ff' },
        { key: 'Kick', name: 'Kick', color: '#34b00f' },
        { key: 'YouTube', name: 'YouTube', color: '#e5484d' }
    ];
    const NS = 'http://www.w3.org/2000/svg';
    const nf = new Intl.NumberFormat((window.ES?.locale || 'tr-TR'));
    const compact = new Intl.NumberFormat((window.ES?.locale || 'tr-TR'), { notation: 'compact', maximumFractionDigits: 1 });
    const timeFmt = new Intl.DateTimeFormat((window.ES?.locale || 'tr-TR'), { timeZone: 'Europe/Istanbul', hour: '2-digit', minute: '2-digit' });
    const dayFmt = new Intl.DateTimeFormat((window.ES?.locale || 'tr-TR'), { timeZone: 'Europe/Istanbul', day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });

    function el(name, attrs, parent) {
        const e = document.createElementNS(NS, name);
        for (const k in attrs) e.setAttribute(k, attrs[k]);
        if (parent) parent.appendChild(e);
        return e;
    }

    function niceMax(v) {
        if (v <= 0) return 10;
        const p = Math.pow(10, Math.floor(Math.log10(v)));
        for (const m of [1, 2, 2.5, 5, 10]) if (m * p >= v) return m * p;
        return 10 * p;
    }

    function render(container, history, opts) {
        opts = opts || {};
        container.innerHTML = '';
        container.classList.add('es-chart');
        const points = (history || []).map(h => ({ t: new Date(h.capturedAt), total: h.total || 0, v: h.byPlatform || {} }));
        if (points.length < 2) {
            container.innerHTML = '<div class="es-chart-empty">Grafik için henüz yeterli ölçüm yok. Veriler her dakika toplanıyor.</div>';
            return;
        }
        const series = SERIES.filter(s => points.some(p => p.v[s.key] > 0));

        // Üstte: başlık ve tepe değer, lejant (2+ seri).
        const head = document.createElement('div');
        head.className = 'es-chart-head';
        const peak = points.reduce((a, p) => p.total > a.total ? p : a, points[0]);
        head.innerHTML = `<div><strong>${opts.title || 'İzleyici'}</strong><span class="es-muted"> · tepe ${nf.format(peak.total)} (${timeFmt.format(peak.t)})</span></div>` +
            (series.length > 1 ? `<div class="es-chart-legend">${series.map(s => `<span><i style="background:${s.color}"></i>${s.name}</span>`).join('')}</div>` : '');
        container.appendChild(head);

        const W = Math.max(300, Math.round(container.clientWidth - 32)), H = W < 500 ? 200 : 240, L = 44, R = 60, T = 12, B = 26;
        const svg = el('svg', { viewBox: `0 0 ${W} ${H}`, role: 'img', 'aria-label': `${opts.title || 'İzleyici'} grafiği` }, container);
        const t0 = points[0].t.getTime(), t1 = points[points.length - 1].t.getTime();
        const spanH = (t1 - t0) / 3600000;
        const maxV = niceMax(Math.max(...points.map(p => Math.max(...series.map(s => p.v[s.key] || 0)))));
        const x = t => L + (t - t0) / Math.max(1, t1 - t0) * (W - L - R);
        const y = v => T + (1 - v / maxV) * (H - T - B);

        // Izgara ve eksenler (silik).
        for (let i = 0; i <= 4; i++) {
            const v = maxV * i / 4, yy = y(v);
            el('line', { x1: L, x2: W - R, y1: yy, y2: yy, class: i === 0 ? 'axis' : 'grid' }, svg);
            el('text', { x: L - 8, y: yy + 4, 'text-anchor': 'end', class: 'tick' }, svg).textContent = compact.format(v);
        }
        const ticks = W < 500 ? 3 : 5;
        for (let i = 0; i <= ticks; i++) {
            const tt = t0 + (t1 - t0) * i / ticks;
            el('text', { x: x(tt), y: H - 6, 'text-anchor': i === 0 ? 'start' : i === ticks ? 'end' : 'middle', class: 'tick' }, svg)
                .textContent = (spanH > 24 ? dayFmt : timeFmt).format(new Date(tt));
        }

        // Çizgiler ve uçta doğrudan etiket.
        const ends = [];
        for (const s of series) {
            const d = points.map((p, i) => `${i ? 'L' : 'M'}${x(p.t.getTime()).toFixed(1)},${y(p.v[s.key] || 0).toFixed(1)}`).join('');
            el('path', { d, fill: 'none', stroke: s.color, 'stroke-width': 2, 'stroke-linejoin': 'round', 'stroke-linecap': 'round' }, svg);
            ends.push({ s, y: y(points[points.length - 1].v[s.key] || 0) });
        }
        ends.sort((a, b) => a.y - b.y);
        for (let i = 1; i < ends.length; i++) if (ends[i].y - ends[i - 1].y < 14) ends[i].y = ends[i - 1].y + 14;
        for (const e of ends) el('text', { x: W - R + 8, y: e.y + 4, class: 'end-label' }, svg).textContent = e.s.name;

        // Üzerine gelince dikey çizgi + ipucu.
        const cross = el('line', { y1: T, y2: H - B, class: 'cross', visibility: 'hidden' }, svg);
        const dots = series.map(s => el('circle', { r: 4, fill: s.color, stroke: '#18181c', 'stroke-width': 2, visibility: 'hidden' }, svg));
        const tip = document.createElement('div');
        tip.className = 'es-chart-tip';
        tip.hidden = true;
        container.appendChild(tip);
        const hit = el('rect', { x: L, y: T, width: W - L - R, height: H - T - B, fill: 'transparent' }, svg);

        function show(evt) {
            const r = svg.getBoundingClientRect();
            const px = (evt.clientX - r.left) / r.width * W;
            const tt = t0 + (px - L) / (W - L - R) * (t1 - t0);
            let best = points[0];
            for (const p of points) if (Math.abs(p.t - tt) < Math.abs(best.t - tt)) best = p;
            const bx = x(best.t.getTime());
            cross.setAttribute('x1', bx); cross.setAttribute('x2', bx); cross.setAttribute('visibility', 'visible');
            series.forEach((s, i) => { dots[i].setAttribute('cx', bx); dots[i].setAttribute('cy', y(best.v[s.key] || 0)); dots[i].setAttribute('visibility', 'visible'); });
            tip.innerHTML = `<div class="es-muted">${(spanH > 24 ? dayFmt : timeFmt).format(best.t)}</div>` +
                series.map(s => `<div><i style="background:${s.color}"></i>${s.name}<b>${nf.format(best.v[s.key] || 0)}</b></div>`).join('') +
                (series.length > 1 ? `<div class="total">Toplam<b>${nf.format(best.total)}</b></div>` : '');
            tip.hidden = false;
            const left = bx / W * r.width;
            tip.style.left = Math.min(r.width - tip.offsetWidth - 4, Math.max(4, left + 12)) + 'px';
        }
        function hide() {
            tip.hidden = true;
            cross.setAttribute('visibility', 'hidden');
            dots.forEach(d => d.setAttribute('visibility', 'hidden'));
        }
        hit.addEventListener('pointermove', show);
        hit.addEventListener('pointerdown', show);
        hit.addEventListener('pointerleave', hide);

        // Erişilebilirlik: tablo görünümü.
        const details = document.createElement('details');
        details.className = 'es-chart-table';
        const step = Math.max(1, Math.ceil(points.length / 24));
        const rows = points.filter((_, i) => i % step === 0 || i === points.length - 1);
        details.innerHTML = `<summary>Tablo olarak göster</summary><table><thead><tr><th>Saat</th>${series.map(s => `<th>${s.name}</th>`).join('')}<th>Toplam</th></tr></thead><tbody>` +
            rows.map(p => `<tr><td>${(spanH > 24 ? dayFmt : timeFmt).format(p.t)}</td>${series.map(s => `<td>${nf.format(p.v[s.key] || 0)}</td>`).join('')}<td>${nf.format(p.total)}</td></tr>`).join('') +
            '</tbody></table>';
        container.appendChild(details);
    }

    // Pencere boyutu değişince grafikleri yeniden çiz.
    const drawn = new Map();
    let resizeTimer = null;
    window.addEventListener('resize', () => {
        clearTimeout(resizeTimer);
        resizeTimer = setTimeout(() => drawn.forEach((args, el) => { if (el.isConnected) render(el, args[0], args[1]); else drawn.delete(el); }), 200);
    });

    window.EsViewerChart = { render: (el, history, opts) => { drawn.set(el, [history, opts]); render(el, history, opts); } };
})();
