import { useState } from 'react';
import { fmtNumber, fmtTime, base } from '../shared/api.js';
import { useAnimatedNumber, useChanged } from '../shared/hooks.js';
import ViewerChart from './ViewerChart.jsx';

const PLACEHOLDER = '/images/logo/favicon.ico';
const PLATFORM_ORDER = ['Twitch', 'Kick', 'YouTube', 'Other'];

export function TeamLogo({ team }) {
    return (
        <img
            src={team?.logoUrl || PLACEHOLDER}
            alt=""
            loading="lazy"
            onError={e => { e.currentTarget.onerror = null; e.currentTarget.src = PLACEHOLDER; }}
        />
    );
}

function Team({ team, right }) {
    if (!team) return <div className={`lb-team ${right ? 'right' : ''}`}><span className="lb-team-name">TBD</span></div>;
    return (
        <a className={`lb-team ${right ? 'right' : ''}`} href={`${base()}/Teams/Details/${team.teamId}`}>
            <TeamLogo team={team} />
            <span className="lb-team-name">{team.name}</span>
        </a>
    );
}

function PlatformBar({ byPlatform, total }) {
    const parts = PLATFORM_ORDER.filter(p => byPlatform?.[p]).map(p => ({ p, v: byPlatform[p] }));
    if (!total || !parts.length) return null;
    return (
        <div className="lb-platforms">
            <div className="lb-bar" role="img" aria-label={parts.map(x => `${x.p} ${fmtNumber(x.v)}`).join(', ')}>
                {parts.map(x => <span key={x.p} className={`seg ${x.p.toLowerCase()}`} style={{ width: `${(x.v / total) * 100}%` }} />)}
            </div>
            <div className="lb-bar-legend">
                {parts.map(x => <span key={x.p} className={x.p.toLowerCase()}><i />{x.p} {fmtNumber(x.v)}</span>)}
            </div>
        </div>
    );
}

export default function MatchCard({ item }) {
    const { match: m, tournament } = item;
    const [a, b] = m.opponents;
    const scoreKey = `${a?.score ?? 0}:${b?.score ?? 0}`;
    const flash = useChanged(scoreKey);
    const viewers = useAnimatedNumber(item.totalViewers || 0);
    const [chart, setChart] = useState(false);
    const streams = (item.streams || []).filter(s => s.isLive).slice(0, 4);

    return (
        <article className={`lb-card ${flash ? 'es-flash' : ''}`}>
            <header className="lb-card-head">
                <span className="es-badge live">{window.esT('CANLI')}</span>
                <span className="lb-tournament" title={tournament?.displayName}>{tournament?.displayName}</span>
            </header>
            <div className="lb-teams">
                <Team team={a} />
                <div className="lb-score">
                    <span className="score">{a?.score ?? 0} : {b?.score ?? 0}</span>
                    <small>{m.bestOf ? `Bo${m.bestOf} · ` : ''}{fmtTime(m.beginAt || m.scheduledAt)}</small>
                </div>
                <Team team={b} right />
            </div>
            <div className="lb-viewers"><strong>👁 {fmtNumber(viewers)}</strong> {window.esT('izleyici')}</div>
            <PlatformBar byPlatform={item.byPlatform} total={item.totalViewers} />
            {streams.length > 0 && (
                <ul className="lb-streams">
                    {streams.map(s => (
                        <li key={`${s.platform}-${s.channel}`}>
                            <a className={`home-stream ${s.platform.toLowerCase()}`} href={s.url} target="_blank" rel="noopener" title={s.title || ''}>
                                {s.displayName || s.channel}
                                {s.language ? ` (${s.language.toUpperCase()})` : ''}
                                {s.isOfficial ? ' ✓' : ''}
                                {s.viewerCount ? ` · ${fmtNumber(s.viewerCount)}` : ''}
                            </a>
                        </li>
                    ))}
                </ul>
            )}
            <button type="button" className="lb-chart-toggle" aria-expanded={chart} onClick={() => setChart(c => !c)}>
                📈 {chart ? window.esT('Grafiği gizle') : window.esT('İzleyici grafiği')}
            </button>
            {chart && <ViewerChart matchId={m.id} />}
        </article>
    );
}
