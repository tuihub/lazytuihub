import optimizeLocales from '@react-aria/optimize-locales-plugin';
import babel from '@rolldown/plugin-babel';
import react, { reactCompilerPreset } from '@vitejs/plugin-react';
import macros from 'unplugin-parcel-macros';

export const supportedLocales = ['en-US', 'zh-CN', 'ja-JP'];

const adobeFontsModulePattern =
  /[/\\]@react-spectrum[/\\]s2[/\\]dist[/\\]private[/\\]Fonts\.(?:mjs|cjs)$/;
const adobeFontFacesPattern =
  /[/\\]@react-spectrum[/\\]s2[/\\]dist[/\\]private[/\\]font-faces(?:\.css|_css\.(?:mjs|cjs))$/;
const reactCompilerRuntimePattern = /[/\\]react-compiler-runtime[/\\]/;

export function filterKnownRolldownWarnings(warning, warn) {
  const sourceId = warning.id ?? warning.loc?.file ?? '';
  if (
    warning.code === 'MODULE_LEVEL_DIRECTIVE' &&
    warning.message?.includes('"use no memo"') &&
    reactCompilerRuntimePattern.test(sourceId)
  ) {
    return;
  }
  warn(warning);
}

/**
 * Strips @react-spectrum/s2's built-in Adobe Clean Typekit loader and @font-face rules
 * so LazyTuiHub never bundles proprietary Adobe fonts or requests use.typekit.net at runtime.
 */
export function stripAdobeFontsPlugin() {
  return {
    name: 'lazytuihub-strip-adobe-fonts',
    enforce: 'pre',
    load(id) {
      const cleanId = id.split('?', 1)[0];
      if (adobeFontsModulePattern.test(cleanId)) {
        return 'export function Fonts() { return null; }\n';
      }
      if (adobeFontFacesPattern.test(cleanId)) {
        return '';
      }
      return null;
    },
  };
}

export function createWebPlugins() {
  return [
    macros.vite(),
    stripAdobeFontsPlugin(),
    {
      ...optimizeLocales.vite({ locales: supportedLocales }),
      enforce: 'pre',
    },
    react(),
    babel({
      presets: [reactCompilerPreset()],
    }),
  ];
}
