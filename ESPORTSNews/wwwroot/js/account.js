// Giriş ve kayıt sayfaları: şifre göster/gizle, şifre gücü göstergesi, şifre eşleşme uyarısı.
(function () {
    document.querySelectorAll('.acc-eye').forEach(function (btn) {
        var input = document.getElementById(btn.getAttribute('aria-controls'));
        if (!input) return;
        btn.setAttribute('aria-pressed', 'false');
        btn.addEventListener('click', function () {
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            btn.setAttribute('aria-pressed', show ? 'true' : 'false');
            btn.setAttribute('aria-label', show ? btn.dataset.hide : btn.dataset.show);
            input.focus();
        });
    });

    var pass = document.querySelector('.acc-register #password');
    var meter = document.getElementById('pass-meter');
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
            label.textContent = level === 0 ? meter.dataset.hint
                : v.length < 8 ? meter.dataset.hint
                : level === 1 ? meter.dataset.weak : level === 2 ? meter.dataset.medium : meter.dataset.strong;
        });
    }

    var confirm = document.getElementById('confirmPassword');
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
})();
