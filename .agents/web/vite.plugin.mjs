import { existsSync } from 'node:fs';
import { resolve } from 'node:path';
import { defineConfig } from 'vite';
import { createWebPlugins, filterKnownRolldownWarnings } from './vite.shared.mjs';

const vanillaEntry = resolve(process.cwd(), 'src/index.ts');
const isVanillaEntry = existsSync(vanillaEntry);

export default defineConfig({
  root: process.cwd(),
  define: {
    'process.env.NODE_ENV': JSON.stringify('production'),
  },
  plugins: isVanillaEntry ? [] : createWebPlugins(),
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    target: 'es2022',
    cssCodeSplit: false,
    cssMinify: 'lightningcss',
    lib: {
      entry: isVanillaEntry ? vanillaEntry : resolve(process.cwd(), 'src/index.tsx'),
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
