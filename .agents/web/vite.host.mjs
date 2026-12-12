import { defineConfig } from 'vite';
import { createWebPlugins, filterKnownRolldownWarnings } from './vite.shared.mjs';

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
      onwarn: filterKnownRolldownWarnings,
      output: {
        codeSplitting: {
          groups: [
            {
              name: 's2-styles',
              test: /(?:macro-.*\.css$|@react-spectrum[\\/]s2[\\/].*\.css$)/,
              priority: 30,
            },
            {
              name: 'react-vendor',
              test: /node_modules[\\/](?:react|react-dom|scheduler|react-compiler-runtime|react-intl|@formatjs[\\/][^\\/]+|intl-messageformat|@tanstack[\\/]react-query|@tanstack[\\/]query-core|zustand)[\\/]/,
              priority: 25,
            },
            {
              name: 'aria-vendor',
              test: /node_modules[\\/](?:@react-aria|@react-stately|@internationalized|react-aria|react-stately|react-aria-components)[\\/]/,
              priority: 20,
              tags: ['$initial'],
            },
            {
              name: 'spectrum-vendor',
              test: /node_modules[\\/]@react-spectrum[\\/]/,
              priority: 15,
              tags: ['$initial'],
            },
          ],
        },
      },
    },
  },
});
