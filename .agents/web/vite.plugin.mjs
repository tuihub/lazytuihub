import { resolve } from 'node:path';
import { defineConfig } from 'vite';
import { createWebPlugins, filterKnownRolldownWarnings } from './vite.shared.mjs';

export default defineConfig({
  root: process.cwd(),
  define: {
    'process.env.NODE_ENV': JSON.stringify('production'),
  },
  plugins: createWebPlugins(),
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    target: 'es2022',
    cssCodeSplit: false,
    cssMinify: 'lightningcss',
    lib: {
      entry: resolve(process.cwd(), 'src/index.tsx'),
      formats: ['es'],
      fileName: () => 'index.js',
      cssFileName: 'style',
    },
    rolldownOptions: {
      onwarn: filterKnownRolldownWarnings,
      output: {
        codeSplitting: false,
      },
    },
  },
});
