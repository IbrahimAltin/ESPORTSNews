// ESPORTSNews React adacıkları: her giriş (entry) ayrı bir dosya olarak ESPORTSNews/wwwroot/islands altına derlenir.
// Dosya adlarında hash yok; önbellek kırma işini Razor'daki asp-append-version yapar.
import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

export default defineConfig({
    plugins: [react()],
    build: {
        outDir: '../ESPORTSNews/wwwroot/islands',
        emptyOutDir: true,
        sourcemap: false,
        rollupOptions: {
            input: {
                'live-board': 'src/live-board/main.jsx',
            },
            output: {
                entryFileNames: '[name].js',
                chunkFileNames: 'chunks/[name].js',
                assetFileNames: '[name][extname]',
            },
        },
    },
});
