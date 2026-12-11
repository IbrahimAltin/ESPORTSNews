// Giriş ve kayıt penceresi.
// - Menüdeki (ve sayfadaki) Giriş/Kayıt bağlantıları sayfadan çıkmadan, sayfanın önünde ortalanmış bir pencere açar;
//   arka plan bulanıklaşır. JavaScript yoksa bağlantı normal sayfayı açar (o sayfa da aynı pencere görünümündedir).
// - Pencere içindeki form fetch ile gönderilir: hata varsa pencere yeni içerikle yenilenir, başarılıysa sayfa
//   sunucunun verdiği adrese gider. Esc, × ve pencere dışına tıklama kapatır.
// - Şifre göster/gizle, şifre gücü göstergesi, şifre eşleşme uyarısı.
(function () {
    var ACCOUNT = /\/Account\/(Login|Register)(\?|$)/i;
    var modal = null, lastFocus = null;

    function isAccountLink(a) {
        return a && a.origin === location.origin && ACCOUNT.test(a.pathname + (a.search ? '?' : ''));
    }

    function withReturn(href) {
        var u = new URL(href, location.href);
        if (!u.searchParams.get('returnUrl') && !ACCOUNT.test(location.pathname + '?'))
            u.searchParams.set('returnUrl', location.pathname + location.search);
        return u.toString();
    }

    function parseOverlay(html) {
        var doc = new DOMParser().parseFromString(html, 'text/html');
        return doc.querySelector('.acc-overlay');
    }

    function close() {
        if (!modal) return;
        if (modal.dataset.standalone) {
            // Doğrudan açılan sayfa: kapatınca gelinen sayfaya (ya da ana sayfaya) dön.
            var c = modal.querySelector('.acc-close');
            location.href = c ? c.href : '/';
            return;
        }
        modal.remove();
        modal = null;
        document.documentElement.classList.remove('acc-open');
        document.removeEventListener('keydown', onKey, true);
        if (lastFocus && lastFocus.focus) lastFocus.focus();
    }

    function onKey(e) {
        if (e.key === 'Escape') { e.preventDefault(); close(); return; }
        if (e.key === 'Tab' && modal) {
            // Odak pencerenin içinde kalsın.
            var f = modal.querySelectorAll('a[href], button:not([disabled]), input:not([type=hidden]), [tabindex]:not([tabindex="-1"])');
            if (!f.length) return;
            var first = f[0], last = f[f.length - 1];
            if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
            else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
        }
    }

    function show(overlay) {
        if (modal) modal.replaceWith(overlay); else document.body.appendChild(overlay);
        var standalone = modal && modal.dataset.standalone;
        modal = overlay;
        if (standalone) modal.dataset.standalone = '1';
        document.documentElement.classList.add('acc-open');
        document.addEventListener('keydown', onKey, true);
        init(modal);
        var focus = modal.querySelector('[aria-invalid="true"]') || modal.querySelector('input:not([type=hidden])');
        if (focus) focus.focus();
    }

    function open(href) {
        lastFocus = modal ? lastFocus : document.activeElement;
        return fetch(withReturn(href), { headers: { 'X-Requested-With': 'fetch' }, credentials: 'same-origin' })
            .then(function (r) {
                if (!r.ok || !ACCOUNT.test(new URL(r.url).pathname + '?')) { location.href = r.url; return; }
                return r.text().then(function (html) {
                    var o = parseOverlay(html);
                    if (o) show(o); else location.href = href;
                });
            })
            .catch(function () { location.href = href; });
    }

    function submit(form) {
        var box = form.closest('.acc');
        box.classList.add('is-busy');
        fetch(form.action, {
            method: 'POST', body: new FormData(form), credentials: 'same-origin',
            headers: { 'X-Requested-With': 'fetch' }
        }).then(function (r) {
            var type = r.headers.get('Content-Type') || '';
            if (type.indexOf('application/json') >= 0)
                return r.json().then(function (j) { location.href = j.redirect || '/'; });
            return r.text().then(function (html) {
                var o = parseOverlay(html);
                if (o) show(o); else location.reload();
            });
        }).catch(function () {
            box.classList.remove('is-busy');
            form.submit();
        });
    }

    // Bağlantılar: Giriş/Kayıt sayfasına giden her bağlantı pencere açar (yeni sekme ve değiştirici tuşlar hariç).
    document.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        var a = e.target.closest && e.target.closest('a[href]');
        if (!a || a.target === '_blank') return;
        if (a.classList.contains('acc-close')) {
            if (modal && modal.contains(a) && !modal.dataset.standalone) { e.preventDefault(); close(); }
            return;
        }
        if (!isAccountLink(a)) return;
        e.preventDefault();
        open(a.href);
    });

    // Pencere dışına (bulanık alana) tıklama kapatır; doğrudan açılan sayfada ise geri dönüş adresine gider.
    document.addEventListener('mousedown', function (e) {
        if (modal && e.target === modal) close();
    });

    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!modal || !modal.contains(form) || !form.classList.contains('acc-form')) return;
        e.preventDefault();
        submit(form);
    });

    function init(root) {
        root.querySelectorAll('.acc-eye').forEach(function (btn) {
            var input = root.querySelector('#' + btn.getAttribute('aria-controls'));
            if (!input) return;
            btn.setAttribute('aria-pressed', 'false');
            btn.addEventListener('click', function () {
                var showPass = input.type === 'password';
                input.type = showPass ? 'text' : 'password';
                btn.setAttribute('aria-pressed', showPass ? 'true' : 'false');
                btn.setAttribute('aria-label', showPass ? btn.dataset.hide : btn.dataset.show);
                input.focus();
            });
        });

        var pass = root.querySelector('.acc-register #password');
        var meter = root.querySelector('#pass-meter');
        if (pass && meter) {
            var label = meter.querySelector('.acc-hint');
            pass.addEventListener('input', function () {
                var v = pass.value, score = 0;
                if (v.length >= 8) score++;
                if (v.length >= 12) score++;
                if (/[a-zçğıöşü]/.test(v) && /[A-ZÇĞİÖŞÜ]/.test(v)) score++;
                if (/\d/.test(v)) score++;
                if (/[^\p{L}\p{N}]/u.test(v)) score++;
                var level = !v ? 0 : v.length < 8 ? 1 : score <= 2 ? 1 : score <= 3 ? 2 : 3;
                meter.dataset.level = level;
                label.textContent = (level === 0 || v.length < 8) ? meter.dataset.hint
                    : level === 1 ? meter.dataset.weak : level === 2 ? meter.dataset.medium : meter.dataset.strong;
            });
        }

        var confirm = root.querySelector('#confirmPassword');
        if (pass && confirm) {
            var err = confirm.closest('.acc-field').querySelector('.acc-live-err');
            var check = function () {
                var bad = confirm.value.length > 0 && confirm.value !== pass.value;
                err.hidden = !bad;
                err.textContent = bad ? confirm.dataset.mismatch : '';
                if (bad) confirm.setAttribute('aria-invalid', 'true');
                else if (confirm.value) confirm.setAttribute('aria-invalid', 'false');
            };
            confirm.addEventListener('input', check);
            pass.addEventListener('input', function () { if (confirm.value) check(); });
        }
    }

    // Doğrudan açılan giriş/kayıt sayfası (menüden değil): sayfa kaydırılmasın, alanlar çalışsın.
    var standalone = document.querySelector('.acc-overlay');
    if (standalone) {
        modal = standalone;
        modal.dataset.standalone = '1';
        document.documentElement.classList.add('acc-open');
        document.addEventListener('keydown', onKey, true);
        init(standalone);
    }
})();
