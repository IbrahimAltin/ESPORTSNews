import { useCallback, useEffect, useMemo, useState } from 'react';
import { getJson, fmtNumber } from '../shared/api.js';
import { useAnimatedNumber, useLiveRefresh } from '../shared/hooks.js';
import MatchCard from './MatchCard.jsx';
import UpcomingList from './UpcomingList.jsx';

const SORTS = {
    viewers: { label: () => window.esT('En çok izlenen'), fn: (a, b) => (b.totalViewers || 0) - (a.totalViewers || 0) },
    start: { label: () => window.esT('Yeni başlayan'), fn: (a, b) => new Date(b.match.beginAt || 0) - new Date(a.match.beginAt || 0) },
};

function readUrlGame(fallback) {
    return new URLSearchParams(location.search).get('game') || fallback;
}

export default function LiveBoard({ initialGame }) {
    const [games, setGames] = useState([]);
    const [live, setLive] = useState(null);
    const [upcoming, setUpcoming] = useState(null);
    const [error, setError] = useState(false);
    const [game, setGame] = useState(() => readUrlGame(initialGame));
    const [sort, setSort] = useState('viewers');
    const [updatedAt, setUpdatedAt] = useState(null);

    const load = useCallback(async () => {
        try {
            const [g, l, u] = await Promise.all([
                getJson('/api/v1/games'),
                getJson('/api/v1/matches?status=Live&take=50'),
                getJson('/api/v1/matches?status=Upcoming&take=30'),
            ]);
            setGames(g); setLive(l); setUpcoming(u); setError(false); setUpdatedAt(new Date());
        } catch {
            setError(true);
        }
    }, []);

    useEffect(() => { load(); }, [load]);
    useLiveRefresh(load);

    // Seçili oyun adres çubuğunda tutulur, bağlantı paylaşılabilir.
    useEffect(() => {
        const url = new URL(location.href);
        if (game) url.searchParams.set('game', game); else url.searchParams.delete('game');
        history.replaceState(null, '', url);
    }, [game]);

    const shownLive = useMemo(() => (live || [])
        .filter(i => !game || i.tournament?.game === game)
        .sort(SORTS[sort].fn), [live, game, sort]);
    const shownUpcoming = useMemo(() => (upcoming || [])
        .filter(i => !game || i.tournament?.game === game), [upcoming, game]);

    const totalViewers = shownLive.reduce((t, i) => t + (i.totalViewers || 0), 0);
    const animatedViewers = useAnimatedNumber(totalViewers);
    const chips = games.filter(g => g.liveMatchCount || g.upcomingMatchCount);

    return (
        <div className="lb">
            <div className="lb-summary" aria-live="polite">
                <div className="lb-stat live"><strong>{shownLive.length}</strong><span>{window.esT('canlı maç')}</span></div>
                <div className="lb-stat accent"><strong>{fmtNumber(animatedViewers)}</strong><span>{window.esT('toplam izleyici')}</span></div>
                <div className="lb-stat"><strong>{shownUpcoming.length}</strong><span>{window.esT('yaklaşan maç')}</span></div>
                <div className="lb-updated">
                    {error ? window.esT('Veriler şu an alınamıyor, tekrar denenecek.')
                        : updatedAt ? window.esT('Kendiliğinden yenilenir · son güncelleme {0}', updatedAt.toLocaleTimeString(window.ES?.locale || 'tr-TR', { hour: '2-digit', minute: '2-digit' })) : ''}
                </div>
            </div>

            <div className="lb-toolbar">
                <div className="es-chips lb-games" role="group" aria-label={window.esT('Oyun filtresi')}>
                    <button type="button" className={`es-chip ${!game ? 'active' : ''}`} aria-pressed={!game} onClick={() => setGame('')}>{window.esT('Tümü')}</button>
                    {chips.map(g => (
                        <button key={g.slug} type="button" className={`es-chip ${game === g.slug ? 'active' : ''}`} aria-pressed={game === g.slug} onClick={() => setGame(g.slug)}>
                            {g.name}
                            {g.liveMatchCount ? <span className="es-live"> ● {g.liveMatchCount}</span> : null}
                        </button>
                    ))}
                </div>
                <label className="lb-sort">
                    <span>{window.esT('Sırala')}</span>
                    <select value={sort} onChange={e => setSort(e.target.value)}>
                        {Object.entries(SORTS).map(([k, s]) => <option key={k} value={k}>{s.label()}</option>)}
                    </select>
                </label>
            </div>

            {live === null && !error ? (
                <div className="lb-grid" aria-busy="true">
                    {[0, 1, 2].map(i => <div key={i} className="lb-card lb-card-skel"><div className="es-skel" style={{ height: 150 }} /></div>)}
                </div>
            ) : shownLive.length ? (
                <div className="lb-grid">
                    {shownLive.map(item => <MatchCard key={item.match.id} item={item} />)}
                </div>
            ) : (
                <div className="es-empty">{game ? window.esT('Bu oyunda şu an canlı maç yok.') : window.esT('Şu an canlı maç yok.')}</div>
            )}

            <h2 className="es-subheading">{window.esT('Birazdan başlıyor')}</h2>
            <UpcomingList items={shownUpcoming.slice(0, 8)} loading={upcoming === null && !error} />
        </div>
    );
}
