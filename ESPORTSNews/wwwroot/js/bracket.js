// Faz 11a-1: turnuva ağacı tahmini. Seçimler değişince sonraki turların adayları yeniden hesaplanır;
// önceki seçimle uyuşmayan sonraki seçimler silinir (sunucu da aynı kuralla doğrular).
(function () {
    var el = document.getElementById('bk-data');
    var form = document.getElementById('bk-form');
    if (!el || !form) return;
    var d = JSON.parse(el.textContent);
    var picks = {};
    Object.keys(d.picks).forEach(function (k) { picks[k] = d.picks[k]; });
    var countEl = document.getElementById('bk-count');
    var champEl = document.getElementById('bk-champ');

    function candidates() {
        var res = {};
        d.nodes.forEach(function (n) {
            var c = n.fixed.slice();
            var holes = [];
            n.prev.forEach(function (p) {
                var pid = p[0], loser = p[1], pc = res[pid] ? res[pid].teams : null, w = picks[pid];
                if (!pc || w == null || pc.indexOf(w) < 0) { holes.push(loser); return; }
                var team = loser ? (pc.length === 2 ? pc.filter(function (x) { return x !== w; })[0] : null) : w;
                if (team != null) c.push(team); else holes.push(loser);
            });
            res[n.id] = { teams: c, holes: holes };
            if (picks[n.id] != null && c.indexOf(picks[n.id]) < 0) delete picks[n.id];
        });
        return res;
    }

    function esc(s) { var x = document.createElement('span'); x.textContent = s; return x.innerHTML; }

    function render() {
        var res = candidates();
        d.nodes.forEach(function (n) {
            var box = form.querySelector('[data-slots="' + n.id + '"]');
            if (!box) return;
            var html = '';
            res[n.id].teams.forEach(function (id) {
                var t = d.teams[id] || { n: '?', l: '' };
                var on = picks[n.id] === id;
                html += '<label class="bk-slot' + (on ? ' picked' : '') + '"><input type="radio" name="p[' + n.id + ']" value="' + id + '"' + (on ? ' checked' : '') + ' />' +
                    '<img src="' + esc(t.l) + '" alt="" loading="lazy" /><span>' + esc(t.n) + '</span></label>';
            });
            res[n.id].holes.forEach(function (loser) {
                html += '<div class="bk-slot tbd"><span>' + esc(loser ? d.txt.loser : d.txt.winner) + '</span></div>';
            });
            box.innerHTML = html;
        });
        var done = Object.keys(picks).length;
        if (countEl) countEl.textContent = done + ' / ' + d.nodes.length;
        var fin = d.nodes.filter(function (n) { return n.final; })[0];
        if (champEl && fin) {
            var c = picks[fin.id] != null ? d.teams[picks[fin.id]] : null;
            var strong = champEl.querySelector('strong');
            if (strong) strong.textContent = c ? c.n : d.txt.none;
        }
    }

    form.addEventListener('change', function (e) {
        var m = /^p\[(\d+)\]$/.exec(e.target.name || '');
        if (!m) return;
        picks[m[1]] = parseInt(e.target.value, 10);
        render();
    });
    render();
})();
