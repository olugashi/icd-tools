import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react()],
  build: { outDir: '../Icd.Host/wwwroot', emptyOutDir: true },
  server: {
    proxy: {
      '/api': {
        target: 'http://127.0.0.1:8080',
        changeOrigin: true,
        // The server accepts requests from its own origin only.
        headers: { origin: 'http://127.0.0.1:8080', 'sec-fetch-site': 'same-origin' },
      },
    },
  },
  test: { environment: 'jsdom', setupFiles: './src/test-setup.ts' },
});
