import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

const backend = 'http://localhost:5080'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    port: 8200,
    strictPort: true,
    proxy: {
      '/api': backend,
      '/hubs': { target: backend, ws: true },
    },
  },
})
