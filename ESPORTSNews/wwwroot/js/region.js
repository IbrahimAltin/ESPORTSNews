// Bölge tespiti (Faz 9): konum izni varsa koordinattan ülke, yoksa tarayıcı dili.
// Koordinat hiçbir sunucuya gönderilmez; ülke tarayıcıda kaba ülke kutularıyla bulunur ve yalnızca ülke kodu kullanılır.
(function () {
    // [enlem min, enlem max, boylam min, boylam max]
    const BOXES = {
        TR: [35.8, 42.1, 25.6, 44.8], CY: [34.5, 35.7, 32.2, 34.6], AZ: [38.4, 41.9, 44.8, 50.4], DE: [47.3, 55.1, 5.9, 15.0],
        AT: [46.4, 49.0, 9.5, 17.2], CH: [45.8, 47.8, 5.9, 10.5], FR: [41.3, 51.1, -5.2, 9.6], BE: [49.5, 51.5, 2.5, 6.4],
        NL: [50.75, 53.6, 3.3, 7.2], ES: [36.0, 43.8, -9.3, 3.3], PT: [36.9, 42.2, -9.5, -6.2], IT: [36.6, 47.1, 6.6, 18.5],
        PL: [49.0, 54.9, 14.1, 24.2], CZ: [48.5, 51.1, 12.1, 18.9], SK: [47.7, 49.6, 16.8, 22.6], HU: [45.7, 48.6, 16.1, 22.9],
        RO: [43.6, 48.3, 20.2, 29.7], BG: [41.2, 44.2, 22.3, 28.6], GR: [34.8, 41.8, 19.4, 28.3], UA: [44.3, 52.4, 22.1, 40.2],
        BY: [51.2, 56.2, 23.2, 32.8], RU: [41.2, 77.7, 19.6, 180], KZ: [40.5, 55.4, 46.5, 87.3], SE: [55.3, 69.1, 11.1, 24.2],
        NO: [57.9, 71.2, 4.6, 31.1], FI: [59.8, 70.1, 20.5, 31.6], DK: [54.5, 57.8, 8.0, 12.7], GB: [49.9, 58.7, -8.2, 1.8],
        IE: [51.4, 55.4, -10.5, -6.0], US: [24.5, 49.4, -125, -66.9], CA: [41.7, 83.1, -141, -52.6], MX: [14.5, 32.7, -118.4, -86.7],
        BR: [-33.8, 5.3, -74, -34.8], AR: [-55.1, -21.8, -73.6, -53.6], CL: [-56, -17.5, -75.7, -66.4], CO: [-4.2, 12.5, -79, -66.9],
        PE: [-18.4, 0, -81.4, -68.7], SA: [16.3, 32.2, 34.5, 55.7], AE: [22.6, 26.1, 51.6, 56.4], EG: [22, 31.7, 24.7, 36.9],
        IR: [25, 39.8, 44, 63.3], IL: [29.5, 33.3, 34.2, 35.9], JP: [24, 45.6, 122.9, 145.8], KR: [33.1, 38.6, 124.6, 131.9],
        CN: [18.2, 53.6, 73.5, 134.8], TW: [21.9, 25.3, 120, 122], TH: [5.6, 20.5, 97.3, 105.6], VN: [8.4, 23.4, 102.1, 109.5],
        ID: [-11, 6, 95, 141], MY: [0.85, 7.4, 99.6, 119.3], PH: [4.6, 21.1, 116.9, 126.6], IN: [6.7, 35.5, 68.1, 97.4],
        AU: [-43.7, -10.7, 113.3, 153.6], NZ: [-47.3, -34.4, 166.4, 178.6], RS: [42.2, 46.2, 18.8, 23.0], HR: [42.4, 46.6, 13.5, 19.4]
    };

    // Kutular çakışırsa en küçük kutu kazanır (ör. Kıbrıs, Türkiye kutusunun içinde).
    function countryAt(lat, lon) {
        let best = null, bestArea = Infinity;
        for (const [code, [a, b, c, d]] of Object.entries(BOXES)) {
            if (lat < a || lat > b || lon < c || lon > d) continue;
            const area = (b - a) * (d - c);
            if (area < bestArea) { best = code; bestArea = area; }
        }
        return best;
    }

    function locate(timeout = 8000) {
        return new Promise(resolve => {
            if (!navigator.geolocation) return resolve(null);
            navigator.geolocation.getCurrentPosition(
                p => resolve(countryAt(p.coords.latitude, p.coords.longitude)),
                () => resolve(null),
                { enableHighAccuracy: false, timeout, maximumAge: 24 * 3600 * 1000 });
        });
    }

    // Kullanıcıya izin penceresi göstermeden: yalnızca izin daha önce verildiyse konumu kullan.
    async function countryIfGranted() {
        try {
            if (!navigator.permissions) return null;
            const st = await navigator.permissions.query({ name: 'geolocation' });
            return st.state === 'granted' ? await locate() : null;
        } catch { return null; }
    }

    const browserLanguage = () => (navigator.languages?.[0] || navigator.language || '').split('-')[0].toLowerCase() || null;

    window.EsRegion = { countryAt, locate, countryIfGranted, browserLanguage };
})();
