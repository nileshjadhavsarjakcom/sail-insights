import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The .NET API is proxied in development so the browser talks to one origin.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: process.env.SAIL_API_URL ?? 'http://localhost:5080', changeOrigin: true },
    },
  },
  build: {
    chunkSizeWarningLimit: 4000,
  },
})
