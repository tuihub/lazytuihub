import { execFileSync } from 'node:child_process';
import { existsSync, readdirSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const scriptDirectory = dirname(fileURLToPath(import.meta.url));
const repoRoot = resolve(scriptDirectory, '../..');
const viteBin = join(repoRoot, 'node_modules/vite/bin/vite.js');
const hostConfig = join(scriptDirectory, 'vite.host.mjs');
const pluginConfig = join(scriptDirectory, 'vite.plugin.mjs');

function discoverTargets() {
  const targets = [];
  const hostWebDir = join(repoRoot, 'src/LazyTuiHub.Web/web');
  if (existsSync(join(hostWebDir, 'package.json'))) {
    targets.push({ dir: hostWebDir, config: hostConfig });
  }

  const pluginsDir = join(repoRoot, 'plugins');
  if (existsSync(pluginsDir)) {
    const pluginNames = readdirSync(pluginsDir, { withFileTypes: true })
      .filter((entry) => entry.isDirectory())
      .map((entry) => entry.name)
      .sort((left, right) => left.localeCompare(right));

    for (const pluginName of pluginNames) {
      const webDir = join(pluginsDir, pluginName, 'web');
      if (existsSync(join(webDir, 'package.json'))) {
        targets.push({ dir: webDir, config: pluginConfig });
      }
    }
  }

  return targets;
}

export function buildAllWeb() {
  if (!existsSync(viteBin)) {
    throw new Error('Vite is not installed. Run `pnpm install --frozen-lockfile` first.');
  }

  const targets = discoverTargets();
  if (targets.length === 0) {
    throw new Error('No web packages found under src/LazyTuiHub.Web/web or plugins/*/web.');
  }

  for (const target of targets) {
    const label = relative(repoRoot, target.dir);
    console.log(`Building web package: ${label}`);
    execFileSync(process.execPath, [viteBin, 'build', '--config', target.config], {
      cwd: target.dir,
      stdio: 'inherit',
    });
  }
}

if (import.meta.main) {
  buildAllWeb();
}
