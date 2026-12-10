import { useEffect, useRef, useState } from 'react';
import { reducedMotion } from './api.js';

// Sunucu yeni veri olduğunu SignalR ile bildirir (live.js -> "es:live" olayı).
// Bağlantı yoksa belirli aralıklarla kendisi yeniler.
export function useLiveRefresh(callback, fallbackMs = 120000) {
    const ref = useRef(callback);
    ref.current = callback;
    useEffect(() => {
        const handler = () => ref.current();
        window.addEventListener('es:live', handler);
        const timer = setInterval(() => {
            if (document.documentElement.dataset.live !== 'on') ref.current();
        }, fallbackMs);
        return () => { window.removeEventListener('es:live', handler); clearInterval(timer); };
    }, [fallbackMs]);
}

// Sayı değişince eski değerden yeni değere yumuşakça akar.
export function useAnimatedNumber(value, duration = 700) {
    const [shown, setShown] = useState(value);
    const from = useRef(value);
    useEffect(() => {
        const start = from.current;
        if (start === value || reducedMotion()) { from.current = value; setShown(value); return; }
        let raf;
        const t0 = performance.now();
        const step = now => {
            const t = Math.min(1, (now - t0) / duration);
            const e = 1 - Math.pow(1 - t, 3);
            const v = start + (value - start) * e;
            from.current = v;
            setShown(v);
            if (t < 1) raf = requestAnimationFrame(step);
        };
        raf = requestAnimationFrame(step);
        return () => cancelAnimationFrame(raf);
    }, [value, duration]);
    return shown;
}

// Her saniye güncellenen "şimdi" (geri sayımlar için).
export function useNow(intervalMs = 1000) {
    const [now, setNow] = useState(() => Date.now());
    useEffect(() => {
        const t = setInterval(() => setNow(Date.now()), intervalMs);
        return () => clearInterval(t);
    }, [intervalMs]);
    return now;
}

// Bir değer değişince kısa süre true döner (vurgu efekti için).
export function useChanged(value, ms = 1600) {
    const prev = useRef(value);
    const [changed, setChanged] = useState(false);
    useEffect(() => {
        if (prev.current !== value) {
            prev.current = value;
            if (reducedMotion()) return;
            setChanged(true);
            const t = setTimeout(() => setChanged(false), ms);
            return () => clearTimeout(t);
        }
    }, [value, ms]);
    return changed;
}
