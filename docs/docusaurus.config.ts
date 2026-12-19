import type * as Preset from '@docusaurus/preset-classic';
import type { Config } from '@docusaurus/types';
import { themes as prismThemes } from 'prism-react-renderer';

const repoBlobBase = 'https://github.com/tuihub/lazytuihub/blob/main/';

/**
 * Generated docs/api/index.md links to ../../src/... and ../../plugins/... Proto files
 * for GitHub repository browsing. Rewrite those links to GitHub blob URLs during site build
 * without modifying generated files on disk.
 */
function rewriteProtoLinksToGitHub() {
  return function transformer(tree: { children?: unknown[]; type?: string; url?: string }) {
    const visit = (node: { children?: unknown[]; type?: string; url?: string }) => {
      if (node.type === 'link' && typeof node.url === 'string') {
        const match = /^\.\.\/\.\.\/((?:src|plugins)\/.+\.proto)$/.exec(node.url);
        if (match) {
          node.url = `${repoBlobBase}${match[1]}`;
        }
      }
      if (Array.isArray(node.children)) {
        for (const child of node.children) {
          if (child && typeof child === 'object') {
            visit(child as { children?: unknown[]; type?: string; url?: string });
          }
        }
      }
    };
    visit(tree);
  };
}

/**
 * @docusaurus/theme-mermaid 3.10 treats @mermaid-js/layout-elk as an optional peer
 * guarded by __DOCUSAURUS_MERMAID_LAYOUT_ELK_ENABLED__, yet Webpack still resolves
 * the dead dynamic import under strict pnpm node_modules unless aliased to false.
 */
function ignoreOptionalMermaidElkLayout() {
  return {
    name: 'ignore-optional-mermaid-elk-layout',
    configureWebpack() {
      return {
        resolve: {
          alias: {
            '@mermaid-js/layout-elk': false as const,
          },
        },
      };
    },
  };
}

const config: Config = {
  title: 'LazyTuiHub',
  tagline: 'Self-hosted personal digital asset workspace with cold-start trusted plugins',
  favicon: 'img/favicon.svg',
  url: 'https://tuihub.github.io',
  baseUrl: '/lazytuihub/',
  organizationName: 'tuihub',
  projectName: 'lazytuihub',
  onBrokenLinks: 'throw',
  i18n: {
    defaultLocale: 'zh-Hans',
    locales: ['zh-Hans', 'en'],
    localeConfigs: {
      'zh-Hans': {
        label: '简体中文',
        htmlLang: 'zh-CN',
      },
      en: {
        label: 'English',
        htmlLang: 'en-US',
      },
    },
  },
  markdown: {
    format: 'detect',
    mermaid: true,
    hooks: {
      onBrokenMarkdownLinks: 'throw',
    },
  },
  themes: ['@docusaurus/theme-mermaid'],
  presets: [
    [
      'classic',
      {
        docs: {
          path: 'docs',
          routeBasePath: '/',
          sidebarPath: './sidebars.ts',
        },
        blog: false,
        theme: {
          customCss: './src/css/custom.css',
        },
      } satisfies Preset.Options,
    ],
  ],
  plugins: [
    ignoreOptionalMermaidElkLayout,
    [
      '@docusaurus/plugin-content-docs',
      {
        id: 'api',
        path: 'api',
        routeBasePath: 'api',
        sidebarPath: './sidebarsApi.ts',
        remarkPlugins: [rewriteProtoLinksToGitHub],
      },
    ],
  ],
  themeConfig: {
    navbar: {
      title: 'LazyTuiHub',
      items: [
        {
          type: 'docSidebar',
          sidebarId: 'docsSidebar',
          position: 'left',
          label: '文档',
        },
        {
          type: 'docSidebar',
          docsPluginId: 'api',
          sidebarId: 'apiSidebar',
          position: 'left',
          label: 'HTTP API',
        },
        {
          type: 'localeDropdown',
          position: 'right',
        },
        {
          href: 'https://github.com/tuihub/lazytuihub',
          label: 'GitHub',
          position: 'right',
        },
      ],
    },
    footer: {
      style: 'dark',
      links: [
        {
          title: '文档',
          items: [
            {
              label: '插件开发',
              to: '/plugins',
            },
            {
              label: 'HTTP API 参考',
              to: '/api',
            },
          ],
        },
        {
          title: '社区',
          items: [
            {
              label: 'GitHub',
              href: 'https://github.com/tuihub/lazytuihub',
            },
          ],
        },
      ],
      copyright: `Copyright © ${new Date().getFullYear()} TuiHub.`,
    },
    prism: {
      theme: prismThemes.github,
      darkTheme: prismThemes.dracula,
      additionalLanguages: ['csharp', 'bash', 'json', 'sql'],
    },
  } satisfies Preset.ThemeConfig,
};

export default config;
