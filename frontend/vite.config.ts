import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
// /api goes through Vite to the API (also in `vite preview`), so the page and the API are one origin and the
// HttpOnly refresh cookie works without CORS credentials. API_PROXY_TARGET: an API on another address.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    proxy: { '/api': process.env.API_PROXY_TARGET ?? 'http://localhost:5112' },
  },
})
