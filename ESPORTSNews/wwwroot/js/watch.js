// Faz 11a-6: ortak yayın sayfası. Oynatıcı tıklanınca yüklenir; sohbet SignalR ile canlı gelir (bağlantı yoksa
// yoklama); mini tahminler ve maç skoru durum ucundan alınır; sayfa açıkken dakikada bir nabız gönderilir.
(function () {
    const root = document.getElementById('wp-root');
    if (!root) return;
    const esT = window.esT || ((k, ...a) => k.replace(/\{(\d+)\}/g, (_, i) => a[+i]));
    const base = window.ES?.base || '';
    const id = +root.dataset.id;
    const canDelete = root.dataset.canDelete === '1';
    const canMute = root.dataset.canMute === '1';
    const letters = ['A', 'B', 'C', 'D'];
    let state = null, lastId = 0, chatLive = false;

    const el = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
    const token = () => document.querySelector('#wp-token input[name="__RequestVerificationToken"]')?.value || '';
    async function post(url, data) {
        const fd = new FormData();
        fd.append('__RequestVerificationToken', token());
        for (const [k, v] of Object.entries(data || {})) fd.append(k, v);
        const r = await fetch(base + url, { method: 'POST', body: fd, headers: { Accept: 'application/json' }, credentials: 'same-origin' });
        if (r.status === 401) { location.href = base + '/Account/Login?returnUrl=' + encodeURIComponent(location.pathname); return {}; }
        try { return await r.json(); } catch { return { error: esT('Bağlantı hatası, tekrar dene.') }; }
    }
    const fmtTime = iso => new Date(iso).toLocaleTimeString(window.ES?.locale || undefined, { hour: '2-digit', minute: '2-digit' });

    // --- Oynatıcı ---
    document.addEventListener('click', e => {
        const btn = e.target.closest('.wp-player button.wp-play');
        if (!btn) return;
        const box = btn.closest('.wp-player');
        const src = box.dataset.embed;
        if (!src || !/^https:\/\/(player\.twitch\.tv|player\.kick\.com)\//.test(src)) return;
        const f = document.createElement('iframe');
        f.src = src;
        f.title = btn.getAttribute('aria-label') || 'Yayın';
        f.allow = 'autoplay; fullscreen; encrypted-media; picture-in-picture';
        f.allowFullscreen = true;
        f.referrerPolicy = 'strict-origin-when-cross-origin';
        box.replaceChildren(f);
        box.classList.add('playing');
    });

    // --- Sohbet ---
    const list = document.getElementById('wp-chat');
    function addMessage(m) {
        if (!list || m.id <= lastId && list.querySelector(`[data-mid="${m.id}"]`)) return;
        if (list.querySelector(`[data-mid="${m.id}"]`)) return;
        const li = el('li', 'wp-line' + (m.staff ? ' staff' : ''));
        li.dataset.mid = m.id;
        li.dataset.uid = m.uid;
        li.append(el('time', 'wp-time', fmtTime(m.at)), el('strong', 'wp-user', m.user), el('span', 'wp-body', m.body));
        if (canDelete) {
            const del = el('button', 'wp-mod', '✕');
            del.type = 'button'; del.dataset.act = 'del'; del.title = esT('Mesajı sil'); del.setAttribute('aria-label', esT('Mesajı sil'));
            li.append(del);
            if (canMute && !m.staff) {
                const mute = el('button', 'wp-mod', '🔇');
                mute.type = 'button'; mute.dataset.act = 'mute'; mute.title = esT('24 saat sustur'); mute.setAttribute('aria-label', esT('24 saat sustur'));
                li.append(mute);
            }
        }
        const stick = list.scrollHeight - list.scrollTop - list.clientHeight < 60;
        list.append(li);
        lastId = Math.max(lastId, m.id);
        while (list.children.length > 200) list.firstElementChild.remove();
        if (stick) list.scrollTop = list.scrollHeight;
        list.querySelector('.wp-chat-empty')?.remove();
    }
    function removeMessages(ids) { (ids || []).forEach(i => list?.querySelector(`[data-mid="${i}"]`)?.remove()); }
    async function loadMessages() {
        if (!list) return;
        try {
            const r = await fetch(`${base}/OrtakYayin/${id}/Mesajlar?after=${lastId}`, { cache: 'no-store', credentials: 'same-origin' });
            if (!r.ok) return;
            const rows = await r.json();
            rows.forEach(addMessage);
            if (!list.children.length) list.append(el('li', 'wp-chat-empty', esT('Henüz mesaj yok. İlk yazan sen ol!')));
            list.scrollTop = list.scrollHeight;
        } catch { }
    }
    list?.addEventListener('click', async e => {
        const b = e.target.closest('button.wp-mod');
        if (!b) return;
        const li = b.closest('li');
        if (b.dataset.act === 'del') {
            const d = await post(`/OrtakYayin/${id}/Mesaj/${li.dataset.mid}/Sil`);
            if (!d.error) li.remove();
        } else if (b.dataset.act === 'mute') {
            if (!confirm(esT('{0} 24 saat susturulsun ve bu yayındaki mesajları gizlensin mi?', li.querySelector('.wp-user').textContent))) return;
            const d = await post(`/OrtakYayin/${id}/Sustur`, { userId: li.dataset.uid, hours: 24 });
            const msg = document.getElementById('wp-chat-msg');
            if (msg) msg.textContent = d.error || esT('Üye susturuldu.');
        }
    });
    const form = document.getElementById('wp-chat-form');
    form?.addEventListener('submit', async e => {
        e.preventDefault();
        const input = form.querySelector('input[name=body]');
        const body = input.value.trim();
        if (!body) return;
        const btn = form.querySelector('button');
        btn.disabled = true;
        const msg = document.getElementById('wp-chat-msg');
        try {
            const d = await post(`/OrtakYayin/${id}/Mesaj`, { body });
            if (d.error) { if (msg) msg.textContent = d.error; }
            else { input.value = ''; if (msg) msg.textContent = ''; if (d.message) addMessage(d.message); }
        } finally { btn.disabled = false; input.focus(); }
    });

    // --- Durum: maç, mini tahminler, katılım ---
    function renderMatch(m) {
        const box = document.getElementById('wp-match');
        if (!box) return;
        if (!m) { box.hidden = true; return; }
        box.hidden = false;
        box.replaceChildren();
        const head = el('div', 'wp-match-head');
        head.append(el('span', 'es-muted small', m.tournament || ''), el('span', 'qz-pill ' + (m.status === 'live' ? 'live' : m.status === 'finished' ? 'done' : 'upcoming'),
            m.status === 'live' ? '● ' + esT('Canlı') : m.status === 'finished' ? esT('Bitti') : esT('Yakında')));
        const row = el('div', 'wp-score');
        (m.teams || []).forEach((t, i) => {
            const side = el('div', 'wp-team' + (t.winner ? ' win' : ''));
            if (t.logo) { const img = el('img'); img.src = t.logo; img.alt = ''; img.loading = 'lazy'; side.append(img); }
            side.append(el('strong', null, t.name));
            row.append(side);
            if (i === 0) row.append(el('span', 'wp-vs', `${m.teams[0]?.score ?? 0} : ${m.teams[1]?.score ?? 0}`));
        });
        box.append(head, row);
        if (m.viewers > 0) box.append(el('div', 'es-muted small', '👁 ' + esT('Maçı yayınlarda {0} kişi izliyor', m.viewers.toLocaleString(window.ES?.locale))));
    }

    function renderPreds(preds) {
        const box = document.getElementById('wp-preds');
        if (!box) return;
        if (!preds || !preds.length) return;
        box.replaceChildren();
        preds.forEach(p => {
            const card = el('article', 'wp-pred ' + p.state);
            card.dataset.pid = p.id;
            const top = el('div', 'wp-pred-top');
            const label = p.state === 'open' ? esT('Açık') : p.state === 'closed' ? esT('Kapandı, sonuç bekleniyor') : esT('Sonuçlandı');
            top.append(el('span', 'qz-pill ' + (p.state === 'open' ? 'live' : p.state === 'resolved' ? 'done' : ''), label), el('span', 'es-muted small', '+' + p.points + ' ' + esT('puan')));
            if (p.state === 'open') { const c = el('span', 'wp-pred-count'); c.dataset.countdown = p.closesAt; top.append(c); }
            card.append(top, el('strong', 'wp-pred-q', p.question));
            const opts = el('div', 'wp-pred-opts');
            p.options.forEach((o, i) => {
                const n = i + 1;
                const b = el('button', 'wp-opt');
                b.type = 'button'; b.dataset.choice = n;
                b.disabled = p.state !== 'open' || p.mine != null || state?.guest;
                if (p.mine === n) b.classList.add('chosen');
                if (p.correct === n) b.classList.add('correct');
                const pct = p.dist && p.total ? Math.round(p.dist[i] * 100 / p.total) : null;
                if (pct != null) { const bar = el('span', 'wp-opt-bar'); bar.style.width = pct + '%'; b.append(bar); }
                b.append(el('span', 'wp-opt-l', letters[i]), el('span', 'wp-opt-t', o));
                if (pct != null) b.append(el('span', 'wp-opt-n', pct + '%'));
                opts.append(b);
            });
            card.append(opts);
            const foot = el('div', 'es-muted small');
            if (p.won === true) foot.textContent = '✓ ' + esT('Bildin! +{0} sadakat puanı', p.points);
            else if (p.won === false) foot.textContent = esT('Bu sefer olmadı.');
            else if (p.mine != null) foot.textContent = esT('Tahminin alındı.');
            else if (p.state === 'open' && state?.guest) foot.textContent = esT('Tahmin için giriş yap.');
            foot.textContent += (foot.textContent ? ' · ' : '') + esT('{0} tahmin', p.total);
            card.append(foot);
            box.append(card);
        });
        window.esCountdown?.();
    }

    function renderMe(me) {
        const bar = document.getElementById('wp-me-bar'), text = document.getElementById('wp-me-text');
        if (!me || !bar || !text) return;
        const pct = me.qualified ? 100 : Math.min(100, Math.round(me.seconds * 100 / me.need));
        bar.style.width = pct + '%';
        if (me.awarded > 0) text.textContent = '✓ ' + esT('Katılım puanın verildi: +{0}', me.awarded);
        else if (me.qualified) text.textContent = '✓ ' + esT('Katılım şartını sağladın; puan yayın bitince verilir.');
        else text.textContent = esT('İzleme süren: {0} / {1} dakika', Math.floor(me.seconds / 60), Math.round(me.need / 60));
    }

    async function load() {
        try {
            const r = await fetch(`${base}/OrtakYayin/${id}/Durum`, { cache: 'no-store', credentials: 'same-origin' });
            if (!r.ok) return;
            const prev = state?.state;
            state = await r.json();
            root.dataset.state = state.state;
            if (prev && prev !== state.state && (state.state === 'live' || state.state === 'done')) { location.reload(); return; }
            const pill = document.getElementById('wp-pill');
            if (pill && state.state === 'live') { pill.className = 'qz-pill live'; pill.textContent = '● ' + esT('Canlı'); }
            const v = document.getElementById('wp-viewers');
            if (v) { v.hidden = !(state.viewers > 0); if (state.viewers > 0) v.textContent = '👁 ' + esT('Yayında {0} izleyici', state.viewers.toLocaleString(window.ES?.locale)); }
            const w = document.getElementById('wp-watching');
            if (w) w.textContent = state.watching > 0 ? esT('Sayfada {0} üye', state.watching) : '';
            const closed = document.getElementById('wp-chat-closed');
            if (form) { form.hidden = !state.chatOpen; if (closed) closed.hidden = state.chatOpen; }
            renderMatch(state.match);
            renderPreds(state.predictions);
            renderMe(state.me);
        } catch { }
    }

    document.getElementById('wp-preds')?.addEventListener('click', async e => {
        const b = e.target.closest('button.wp-opt');
        if (!b || b.disabled) return;
        const card = b.closest('.wp-pred');
        card.querySelectorAll('button.wp-opt').forEach(x => x.disabled = true);
        b.classList.add('chosen');
        const d = await post(`/OrtakYayin/${id}/Tahmin/${card.dataset.pid}`, { choice: b.dataset.choice });
        const msg = document.getElementById('wp-pred-msg');
        if (msg) msg.textContent = d.error || '';
        load();
    });

    // --- Nabız: yayın canlıyken ve sekme görünürken dakikada bir ---
    async function ping() {
        if (root.dataset.logged !== '1' || document.hidden || state?.state !== 'live') return;
        await post(`/OrtakYayin/${id}/Nabiz`);
    }
    setInterval(ping, 60000);

    // --- Canlı bağlantı ---
    const live = window.esLive;
    if (live) {
        live.connection.on('watchChat', m => {
            if (!m) return;
            if (m.type === 'msg') addMessage(m);
            else if (m.type === 'del') removeMessages(m.ids);
        });
        let t = null;
        live.connection.on('watchUpdated', p => {
            if (p?.reload) { load(); return; }
            clearTimeout(t); t = setTimeout(load, 600);
        });
        const join = () => live.connection.invoke('WatchParty', id).then(() => { chatLive = true; }).catch(() => setTimeout(join, 5000));
        live.ready.then(join);
        live.connection.onreconnected(() => { join(); loadMessages(); load(); });
        live.connection.onreconnecting?.(() => { chatLive = false; });
    }
    window.addEventListener('es:live', () => { if (state?.match) load(); });
    document.addEventListener('visibilitychange', () => { if (!document.hidden) { load(); loadMessages(); } });
    setInterval(() => { if (!document.hidden) load(); }, 30000);
    setInterval(() => { if (!document.hidden && !chatLive) loadMessages(); }, 8000);
    loadMessages();
    load().then(ping);
})();
