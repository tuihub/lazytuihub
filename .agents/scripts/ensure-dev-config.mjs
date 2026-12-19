import { access, mkdir, writeFile } from 'node:fs/promises';
import path from 'node:path';

const target = path.resolve(process.argv[2] ?? '.local/workspace/config.toml');
await mkdir(path.dirname(target), { recursive: true });
try {
  await access(target);
} catch (error) {
  if (error.code !== 'ENOENT') throw error;
  await writeFile(
    target,
    ['workspace = "{ConfigDir}"', 'urls = "http://127.0.0.1:5170"', ''].join('\n'),
  );
}
