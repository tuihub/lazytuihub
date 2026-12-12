import { defineConfig } from 'vite';
import { createWebPlugins } from './vite.shared.mjs';

const apiTarget = process.env.LAZYTUIHUB_API_TARGET ?? 'http://127.0.0.1:5170';

export default defineConfig({
  root: process.cwd(),
  plugins: createWebPlugins(),
  server: {
    proxy: {
      '/api': apiTarget,
      '/v1': apiTarget,
      '/plugins': apiTarget,
    },
  },
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    target: 'es2022',
    cssMinify: 'lightningcss',
    rolldownOptions: {
      output: {
        codeSplitting: {
          groups: [
            {
              name: 's2-styles',
              test: /(?:macro-.*\.css$|@react-spectrum\/s2\/.*\.css$)/,
            },
          ],
        },
      },
    },
  },
});
