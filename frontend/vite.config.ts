/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      // Same-origin in development: the browser only talks to Vite, which forwards API calls to the backend.
      '/api': {
        target: 'https://localhost:7100',
        // The ASP.NET Core development certificate is self-signed.
        secure: false,
      },
      // Dev-only fake Stripe checkout page (Stripe:UseFakeGateway, docs/payments.md §8).
      '/dev': {
        target: 'https://localhost:7100',
        secure: false,
      },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    restoreMocks: true,
  },
});
