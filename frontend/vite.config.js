import { defineConfig } from 'vite';

// Frontend :5173'te çalışır. Backend'e (http://localhost:5000) doğrudan CORS ile gider.
export default defineConfig({
  server: {
    port: 5173,
    strictPort: true
  }
});
