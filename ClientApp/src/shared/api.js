// Sitenin kendi /api/v1 uçlarına istek atar.
export async function getJson(url, signal) {
    const res = await fetch(url, { headers: { Accept: 'application/json' }, signal });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    return res.json();
}

export const numberFormat = new Intl.NumberFormat((window.ES?.locale || 'tr-TR'));
export const fmtNumber = n => numberFormat.format(Math.round(n || 0));

const timeFormat = new Intl.DateTimeFormat((window.ES?.locale || 'tr-TR'), {
    timeZone: 'Europe/Istanbul', day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit',
});
export const fmtTime = d => (d ? timeFormat.format(new Date(d)) : window.esT('Tarih belirsiz'));

// Sayfadaki dil sözlüğü (_Layout'taki window.t). Anahtar Türkçe metnin kendisidir.
export const base = () => window.ES?.base || '';

export const reducedMotion = () =>
    window.EsMotion?.reduced ?? window.matchMedia('(prefers-reduced-motion: reduce)').matches;
