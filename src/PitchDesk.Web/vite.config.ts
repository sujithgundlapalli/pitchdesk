import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  build: {
    outDir: 'dist',
    sourcemap: false,
    rollupOptions: {
      output: {
        // The editor and the auth library are big and change rarely - splitting them
        // keeps them cached across deployments.
        manualChunks: {
          msal: ['@azure/msal-browser', '@azure/msal-react'],
          editor: ['@tiptap/react', '@tiptap/starter-kit'],
          react: ['react', 'react-dom', 'react-router-dom'],
        },
      },
    },
  },
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5080',
        changeOrigin: true,
      },
    },
  },
})
