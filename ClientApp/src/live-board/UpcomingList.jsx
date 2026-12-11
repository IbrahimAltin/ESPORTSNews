import { fmtTime } from '../shared/api.js';
import { useNow } from '../shared/hooks.js';
import { TeamLogo } from './MatchCard.jsx';

function countdown(ms) {
    if (ms <= 0) return window.esT('başlamak üzere');
    const s = Math.floor(ms / 1000);
    const d = Math.floor(s / 86400), h = Math.floor((s % 86400) / 3600), m = Math.floor((s % 3600) / 60), sec = s % 60;
    if (d > 0) return window.esT('{0} gün {1} sa', d, h);
    if (h > 0) return window.esT('{0} sa {1} dk', h, m);
    return window.esT('{0} dk {1} sn', m, String(sec).padStart(2, '0'));
}

export default function UpcomingList({ items, loading }) {
    const now = useNow();
    if (loading) return <div className="lb-upcoming"><div className="es-skel" style={{ height: 60 }} /></div>;
    if (!items.length) return <div className="es-empty">{window.esT('Yaklaşan maç bilgisi yok.')}</div>;
    return (
        <ol className="lb-upcoming">
            {items.map(({ match: m, tournament }) => {
                const [a, b] = m.opponents;
                const at = m.scheduledAt ? new Date(m.scheduledAt).getTime() : null;
                const soon = at && at - now < 3600_000;
                return (
                    <li key={m.id} className={soon ? 'soon' : ''}>
                        <span className="lb-up-time" title={fmtTime(m.scheduledAt)}>{at ? countdown(at - now) : window.esT('Tarih belirsiz')}</span>
                        <span className="lb-up-teams">
                            <TeamLogo team={a} /> {a?.name ?? 'TBD'} <em>vs</em> {b?.name ?? 'TBD'} <TeamLogo team={b} />
                        </span>
                        <span className="lb-up-tour">{tournament?.displayName}</span>
                    </li>
                );
            })}
        </ol>
    );
}
