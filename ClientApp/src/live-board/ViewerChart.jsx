import { useEffect, useRef, useState } from 'react';
import { getJson } from '../shared/api.js';
import { useLiveRefresh } from '../shared/hooks.js';

// Sitedeki mevcut SVG grafik çizicisini (viewer-chart.js) kullanır; görünüm diğer sayfalarla aynı kalır.
export default function ViewerChart({ matchId }) {
    const box = useRef(null);
    const [failed, setFailed] = useState(false);
    const [loaded, setLoaded] = useState(false);

    const draw = async () => {
        try {
            const data = await getJson(`/api/v1/matches/${encodeURIComponent(matchId)}/viewers?hours=12`);
            if (box.current && window.EsViewerChart) window.EsViewerChart.render(box.current, data.history, { title: window.esT('Maç izleyicisi') });
            setFailed(false);
            setLoaded(true);
        } catch {
            setFailed(true);
        }
    };

    useEffect(() => { draw(); }, [matchId]);
    useLiveRefresh(draw);

    return (
        <div className="lb-chart">
            {failed ? <div className="es-chart-empty">{window.esT('Grafik şu an yüklenemedi.')}</div> : null}
            {!loaded && !failed ? <div className="es-skel" style={{ height: 180 }} /> : null}
            {/* Bu kutunun içini viewer-chart.js çizer; React burada çocuk öğe tutmaz. */}
            <div ref={box} />
        </div>
    );
}
