// Sitenin kendi /api/v1 uçlarına istek atar.
export async function getJson(url, signal) {
    const res = await fetch(url, { headers: { Accept: 'application/json' }, signal });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    return res.json();
}

export const numberFormat = new Intl.NumberFormat('tr-TR');
export const fmtNumber = n => numberFormat.format(Math.round(n || 0));

const timeFormat = new Intl.DateTimeFormat('tr-TR', {
    timeZone: 'Europe/Istanbul', day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit',
});
export const fmtTime = d => (d ? timeFormat.format(new Date(d)) : 'Tarih belirsiz');

export const reducedMotion = () =>
    window.EsMotion?.reduced ?? window.matchMedia('(prefers-reduced-motion: reduce)').matches;
