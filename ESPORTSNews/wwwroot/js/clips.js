// Faz 11a-3: haftanın klibi. Oynatıcı tıklanınca yüklenir (sayfa açılınca üçüncü taraf isteği yok);
// oy düğmesi sayfayı yenilemeden çalışır, JavaScript yoksa form normal gönderilir.
(function () {
    const esT = window.esT || ((k, ...a) => k.replace(/\{(\d+)\}/g, (_, i) => a[+i]));

    document.addEventListener('click', e => {
        const btn = e.target.closest('.cl-player button.cl-play');
        if (!btn) return;
        const box = btn.closest('.cl-player');
        const src = box.dataset.embed;
        if (!src || !/^https:\/\/(clips\.twitch\.tv|www\.youtube-nocookie\.com)\//.test(src)) return;
        const f = document.createElement('iframe');
        f.src = src;
        f.title = btn.getAttribute('aria-label') || 'Klip';
        f.allow = 'autoplay; fullscreen; encrypted-media; picture-in-picture';
        f.allowFullscreen = true;
        f.referrerPolicy = 'strict-origin-when-cross-origin';
        f.loading = 'eager';
        box.replaceChildren(f);
        box.classList.add('playing');
    });

    document.addEventListener('submit', async e => {
        const form = e.target;
        if (form.matches('form[data-confirm]') && !confirm(form.dataset.confirm)) { e.preventDefault(); return; }
        if (!form.matches('.cl-vote-form') || !window.fetch) return;
        e.preventDefault();
        const btn = form.querySelector('button');
        btn.disabled = true;
        try {
            const r = await fetch(form.action, { method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' }, credentials: 'same-origin' });
            if (r.status === 401) { location.href = (document.querySelector('base')?.href || '/') + 'Account/Login?returnUrl=' + encodeURIComponent(location.pathname); return; }
            const d = await r.json();
            btn.querySelector('.cl-count').textContent = d.votes;
            btn.classList.toggle('on', !!d.voted);
            btn.setAttribute('aria-pressed', d.voted ? 'true' : 'false');
            btn.querySelector('.cl-heart').textContent = d.voted ? '♥' : '♡';
            btn.querySelector('.cl-vote-label').textContent = d.voted ? esT('Oy verdin') : esT('Oy ver');
            const left = document.getElementById('cl-left');
            if (left) { left.dataset.left = d.left; left.textContent = '🗳 ' + esT('Kalan oy hakkın: {0}', d.left); }
            let msg = form.parentElement.querySelector('.cl-msg');
            if (d.error) {
                if (!msg) { msg = document.createElement('div'); msg.className = 'cl-msg'; msg.setAttribute('role', 'alert'); form.parentElement.appendChild(msg); }
                msg.textContent = d.error;
            } else if (msg) msg.remove();
        } catch { form.submit(); }
        finally { btn.disabled = false; }
    });
})();
