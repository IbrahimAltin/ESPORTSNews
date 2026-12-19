// Faz 11a-4: quiz geceleri. Akış sunucu saatinden hesaplanır; sayfa her soru açılışında ve kapanışında durumu
// yeniden alır (küçük rastgele gecikmeyle, herkes aynı anda istemesin). SignalR yalnızca cevap sayısını ve
// yöneticinin değişikliklerini haber verir. Metinler textContent ile yazılır.
(function () {
    const esT = window.esT || ((k, ...a) => k.replace(/\{(\d+)\}/g, (_, i) => a[+i]));

    // Geri sayımlar (liste ve bekleme ekranı).
    function fmtLeft(ms) {
        const s = Math.max(0, Math.floor(ms / 1000));
        const d = Math.floor(s / 86400), h = Math.floor(s % 86400 / 3600), m = Math.floor(s % 3600 / 60), r = s % 60;
        if (d > 0) return esT('{0} gün {1} sa', d, h);
        if (h > 0) return esT('{0} sa {1} dk', h, m);
        return m + ':' + String(r).padStart(2, '0');
    }
    let offset = 0; // sunucu saati - yerel saat
    const now = () => Date.now() + offset;
    function countdowns() {
        document.querySelectorAll('[data-countdown]').forEach(el => {
            const left = new Date(el.dataset.countdown).getTime() - now();
            el.textContent = left > 0 ? fmtLeft(left) : esT('Başlıyor...');
        });
    }
    setInterval(countdowns, 1000);
    countdowns();

    const root = document.querySelector('[data-quiz]');
    if (!root) {
        // Sonuçlar hesaplanıyorsa birazdan yenile.
        if (document.querySelector('[data-quiz-settling]')) setTimeout(() => location.reload(), 5000);
        return;
    }
    const id = +root.dataset.quiz;
    const base = (document.querySelector('base')?.getAttribute('href') || '/').replace(/\/?$/, '/');
    const stage = document.getElementById('qz-stage');
    const boardBox = document.getElementById('qz-board');
    const token = document.querySelector('#qz-token input[name="__RequestVerificationToken"]')?.value || '';
    const letters = ['A', 'B', 'C', 'D'];

    let state = null, timer = null, tickTimer = null, sending = false, shownQ = 0, localChoice = null;

    function el(tag, cls, text) {
        const e = document.createElement(tag);
        if (cls) e.className = cls;
        if (text != null) e.textContent = text;
        return e;
    }

    async function load() {
        clearTimeout(timer);
        try {
            const r = await fetch(base + 'Quiz/' + id + '/Durum', { credentials: 'same-origin', cache: 'no-store' });
            if (!r.ok) { timer = setTimeout(load, 5000); return; }
            const d = await r.json();
            offset = new Date(d.now).getTime() - Date.now();
            state = d;
            render();
            plan();
        } catch { timer = setTimeout(load, 4000); }
    }

    // Bir sonraki sınırda yeniden al: soru kapanışı (+pay), sonraki soru açılışı ya da başlangıç.
    function plan() {
        const d = state, jitter = Math.random() * 600;
        let at;
        if (d.state === 'upcoming') at = new Date(d.startsAt).getTime();
        else if (d.state === 'live' && d.question) {
            const closes = new Date(d.question.closesAt).getTime() + 1700;
            at = d.reveal ? new Date(d.question.nextAt).getTime() : closes;
        } else if (d.state === 'done') { setTimeout(() => location.reload(), 2500 + jitter); return; }
        else return;
        const wait = Math.max(300, Math.min(at - now() + jitter, 15000));
        timer = setTimeout(load, wait);
    }

    function render() {
        const d = state;
        if (d.state === 'cancelled' || d.state === 'draft') { location.reload(); return; }
        root.dataset.state = d.state;
        const pill = document.getElementById('qz-pill');
        if (pill && d.state === 'live' && !pill.classList.contains('live')) {
            pill.className = 'qz-pill live';
            pill.textContent = '● ' + esT('Canlı');
            document.querySelectorAll('[data-upcoming-only]').forEach(x => x.remove());
        }
        renderBoard();
        if (d.state === 'upcoming') return; // bekleme ekranı sunucudan geldi
        if (d.state !== 'live' || !d.question) return;
        const q = d.question;
        if (shownQ !== q.id) { localChoice = null; shownQ = q.id; }
        const choice = d.mine ? d.mine.choice : localChoice;

        stage.replaceChildren();
        const head = el('div', 'qz-q-head');
        head.append(el('span', 'qz-q-no', esT('Soru {0}/{1}', q.no, d.total)));
        const tl = el('span', 'qz-q-time');
        head.append(tl);
        stage.append(head);
        const bar = el('div', 'qz-timer'); const fill = el('span'); bar.append(fill); stage.append(bar);
        stage.append(el('h2', 'qz-q-text', q.text));

        const opts = el('div', 'qz-options');
        q.options.forEach((text, i) => {
            const b = el('button', 'qz-opt o' + i);
            b.type = 'button';
            b.dataset.choice = i + 1;
            b.append(el('b', null, letters[i]), el('span', null, text));
            if (d.reveal) {
                const n = d.reveal.dist[i] || 0, tot = d.reveal.dist.reduce((a, x) => a + x, 0) || 1;
                const pct = Math.round(100 * n / tot);
                b.append(el('em', null, pct + '%'));
                b.style.setProperty('--pct', pct + '%');
                b.classList.add('revealed');
                if (i + 1 === d.reveal.correct) b.classList.add('correct');
            }
            if (choice === i + 1) b.classList.add('chosen');
            b.disabled = !!d.reveal || choice != null || !d.open;
            opts.append(b);
        });
        stage.append(opts);

        const foot = el('div', 'qz-q-foot');
        if (d.reveal) {
            if (d.mine) foot.append(el('strong', d.mine.correct ? 'qz-ok' : 'qz-bad', d.mine.correct ? esT('Doğru! +{0} puan', d.mine.score) : esT('Yanlış cevap')));
            else if (!d.guest) foot.append(el('span', 'es-muted', esT('Bu soruyu cevaplamadın.')));
            if (d.reveal.explanation) foot.append(el('div', 'es-muted small', '💡 ' + d.reveal.explanation));
            foot.append(el('div', 'es-muted small', q.no < d.total ? esT('Sıradaki soru birazdan...') : esT('Son soruydu. Sonuçlar birazdan.')));
        } else {
            const ans = el('span', 'es-muted small', esT('{0} kişi cevapladı', q.answered));
            ans.id = 'qz-answered';
            if (choice != null) foot.append(el('strong', 'qz-locked', esT('Cevabın alındı. Süre bitince doğru cevap gösterilecek.')));
            foot.append(ans);
        }
        const msg = el('div', 'qz-msg'); msg.id = 'qz-msg'; msg.setAttribute('role', 'alert');
        foot.append(msg);
        stage.append(foot);

        // Süre çubuğu ve saniye.
        clearInterval(tickTimer);
        const opens = new Date(q.opensAt).getTime(), closes = new Date(q.closesAt).getTime(), next = new Date(q.nextAt).getTime();
        const tick = () => {
            const t = now();
            if (!d.reveal) {
                const left = Math.max(0, closes - t);
                tl.textContent = Math.ceil(left / 1000) + ' ' + esT('sn');
                fill.style.width = (100 * left / (closes - opens)) + '%';
                bar.classList.toggle('urgent', left < 5000);
                if (left <= 0) {
                    opts.querySelectorAll('button').forEach(x => x.disabled = true);
                    tl.textContent = esT('Süre doldu');
                }
            } else {
                const left = Math.max(0, next - t);
                tl.textContent = q.no < d.total ? esT('Sonraki soru: {0} sn', Math.ceil(left / 1000)) : '';
                fill.style.width = '0%';
            }
        };
        tick();
        tickTimer = setInterval(tick, 200);
    }

    function renderBoard() {
        const d = state;
        if (!boardBox || !d.board || d.board.length === 0) return;
        const ol = el('ol', 'qz-board');
        d.board.forEach(r => {
            const li = el('li', r.isMe ? 'me' : null);
            li.append(el('span', 'qz-rank', r.rank), el('span', 'qz-name', r.user), el('span', 'qz-score', r.score));
            ol.append(li);
        });
        const items = [ol];
        if (d.me && d.me.rank > 10) {
            items.push(el('div', 'qz-me-row', esT('Sen: {0}. sıra, {1} puan', d.me.rank, d.me.score)));
        }
        items.push(el('div', 'es-muted small', esT('{0} yarışmacı · {1}/{2} soru kapandı', d.players, d.closed, d.total)));
        boardBox.replaceChildren(...items);
    }

    stage.addEventListener('click', async e => {
        const b = e.target.closest('button.qz-opt');
        if (!b || b.disabled || sending || !state?.question) return;
        sending = true;
        const choice = +b.dataset.choice;
        stage.querySelectorAll('button.qz-opt').forEach(x => x.disabled = true);
        b.classList.add('chosen');
        try {
            const body = new FormData();
            body.append('__RequestVerificationToken', token);
            body.append('questionId', state.question.id);
            body.append('choice', choice);
            const r = await fetch(base + 'Quiz/' + id + '/Cevap', { method: 'POST', body, credentials: 'same-origin', headers: { Accept: 'application/json' } });
            if (r.status === 401) { location.href = base + 'Account/Login?returnUrl=' + encodeURIComponent(location.pathname); return; }
            const d = await r.json();
            if (d.error) {
                const m = document.getElementById('qz-msg');
                if (m) m.textContent = d.error;
                b.classList.remove('chosen');
                if (/zaten|already/i.test(d.error)) load();
            } else {
                localChoice = choice;
                const foot = stage.querySelector('.qz-q-foot');
                if (foot && !foot.querySelector('.qz-locked')) foot.prepend(el('strong', 'qz-locked', esT('Cevabın alındı. Süre bitince doğru cevap gösterilecek.')));
            }
        } catch {
            const m = document.getElementById('qz-msg');
            if (m) m.textContent = esT('Bağlantı hatası, tekrar dene.');
            stage.querySelectorAll('button.qz-opt').forEach(x => { if (!x.classList.contains('chosen')) x.disabled = false; });
            b.classList.remove('chosen');
        } finally { sending = false; }
    });

    const live = window.esLive;
    if (live) {
        live.connection.on('quizUpdated', p => {
            if (!p) return;
            if (p.reload) { load(); return; }
            if (state?.question && p.q === state.question.id && !state.reveal) {
                state.question.answered = p.answered;
                const a = document.getElementById('qz-answered');
                if (a) a.textContent = esT('{0} kişi cevapladı', p.answered);
            }
        });
        const join = () => live.connection.invoke('WatchQuiz', id).catch(() => setTimeout(join, 5000));
        live.ready.then(join);
        live.connection.onreconnected(() => { join(); load(); });
    }
    // Sekme geri gelince ya da güvenlik için yavaş yoklama.
    document.addEventListener('visibilitychange', () => { if (!document.hidden) load(); });
    setInterval(() => { if (!document.hidden && state?.state !== 'live') load(); }, 30000);
    load();
})();
