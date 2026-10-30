import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import path from 'path'
import { readFileSync } from 'node:fs'

const toProxyOrigin = (value: string | undefined, fallback: string) => {
  if (!value || value === 'null' || value === 'undefined') return fallback

  try {
    // Vite proxy requires an absolute origin. Values such as `/api` are
    // client-side base paths and must not be passed as proxy targets.
    return new URL(value).origin
  } catch {
    return fallback
  }
}

const apiProxyTarget  = toProxyOrigin(process.env.VITE_API_PROXY_TARGET || process.env.VITE_API_BASE_URL, 'http://backend:5000')
const wsProxyTarget   = toProxyOrigin(process.env.VITE_WS_PROXY_TARGET || process.env.VITE_WS_BASE_URL,  'ws://backend:5000')
const aiProxyTarget   = toProxyOrigin(process.env.VITE_AI_PROXY_TARGET || process.env.VITE_AI_BASE_URL,  'http://ai-service:8000')
const whepProxyTarget = toProxyOrigin(process.env.VITE_WHEP_PROXY_TARGET || process.env.VITE_WHEP_BASE_URL, 'http://mediamtx:8889')

// https://vitejs.dev/config/
export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: {
      '@': path.resolve(__dirname, './src'),
    },
  },
  server: {
    host: '0.0.0.0',
    port: 3000,
    https: process.env.VITE_HTTPS_CERT && process.env.VITE_HTTPS_KEY ? {
      cert: readFileSync(process.env.VITE_HTTPS_CERT),
      key: readFileSync(process.env.VITE_HTTPS_KEY),
    } : undefined,
    // Proxy API calls to the backend during development (without Nginx)
    proxy: {
      '/api': {
        target: apiProxyTarget,
        changeOrigin: true,
        ws: true,
      },
      '/hubs': {
        target: wsProxyTarget,
        ws: true,
        changeOrigin: true,
      },
      // AI service — HTTP REST + WebSocket (webcam inference, stream ws)
      '/ai': {
        target: aiProxyTarget,
        changeOrigin: true,
        ws: true,
        rewrite: (path) => path.replace(/^\/ai/, ''),
      },
      // MediaMTX WHEP endpoint for WebRTC camera streams
      '/whep': {
        target: whepProxyTarget,
        changeOrigin: true,
        rewrite: (path) => path.replace(/^\/whep/, ''),
      },
    },
  },
  build: {
    outDir: 'dist',
    sourcemap: false,
    rollupOptions: {
      output: {
        manualChunks: {
          // Vendor splitting for better browser caching
          vendor:  ['react', 'react-dom', 'react-router-dom'],
          query:   ['@tanstack/react-query'],
          charts:  ['echarts', 'echarts-for-react'],
          signalr: ['@microsoft/signalr'],
        },
      },
    },
  },
})
