import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { remark } from 'remark';
import remarkFrontmatter from 'remark-frontmatter';
import remarkNoteLinks from '../scripts/remark-note-links.mjs';

const root = fileURLToPath(new URL('../../', import.meta.url));
const options = { repository: false, urlConfig: { headingPrefix: '#', lines: true } };
const processor = remark().use(remarkFrontmatter).use(remarkNoteLinks, options);
const notePath = '.agents/notes/2026-12-07-archive.en.md';
const note = (status, content) =>
  `---\nstatus: ${status}\ncategory: repository\n---\n\n# Decision\n\n${content}\n`;

async function fixture(t, files) {
  const cwd = await mkdtemp(path.join(os.tmpdir(), 'archived note links '));
  t.after(() => rm(cwd, { recursive: true, force: true }));
  for (const [name, content] of Object.entries(files)) {
    const destination = path.join(cwd, name);
    await mkdir(path.dirname(destination), { recursive: true });
    await writeFile(destination, content);
  }
  return cwd;
}

async function lint(cwd, relative = notePath) {
  const file = path.join(cwd, relative);
  return processor.process({ cwd, path: file, value: await readFile(file, 'utf8') });
}

test('archived and rejected notes preserve removed non-Note references without rewriting their contents', async (t) => {
  for (const status of ['archived', 'rejected']) {
    const source = note(
      status,
      '[Source](../../removed.cs), [Dir](../prototypes/removed), [Guide](../../docs/development/renamed-guide.en.md) and [Config][config].\n\n[config]: ../../removed.yml',
    );
    const cwd = await fixture(t, { [notePath]: source });
    const result = await lint(cwd);
    assert.equal(result.messages.length, 0, `${status}: ${result.messages.join('\n')}`);
    assert.match(String(result), /removed\.cs/);
    assert.match(String(result), /renamed-guide\.en\.md/);
    assert.equal(await readFile(path.join(cwd, notePath), 'utf8'), source);
  }
});

test('active, partially superseded notes and ordinary docs retain non-Note target validation', async (t) => {
  const cwd = await fixture(t, { [notePath]: '' });
  for (const status of ['proposed', 'implemented', 'superseded']) {
    await writeFile(
      path.join(cwd, notePath),
      note(status, '[Source](../../removed.cs) and [Guide](../../docs/development/renamed.en.md)'),
    );
    const result = await lint(cwd);
    assert.ok(
      result.messages.some((message) => message.ruleId === 'missing-file'),
      status,
    );
  }
  await writeFile(path.join(cwd, 'guide.md'), note('archived', '[Source](removed.cs)'));
  const result = await lint(cwd, 'guide.md');
  assert.ok(result.messages.some((message) => message.ruleId === 'missing-file'));
});

test('archived and rejected notes still check Note targets, images and existing target headings in the CLI', async (t) => {
  for (const status of ['archived', 'rejected']) {
    const cwd = await fixture(t, {
      [notePath]: note(
        status,
        '[Old](../../removed.cs) [Retired Guide](../../docs/development/retired.en.md) [Document](../../guide.md#absent) [Note](missing.en.md) [Live](../../live.cs#absent) ![Direct](missing.png) ![Outside](../../missing-outside.png) ![Reference][image]\n\n[image]: ../../missing-reference.png',
      ),
      'guide.md': '# Guide\n',
      'live.cs': '# Live\n',
      '.remarkrc.json': JSON.stringify({
        plugins: [
          path.join(root, 'node_modules/remark-frontmatter/index.js'),
          [path.join(root, '.agents/scripts/remark-note-links.mjs'), options],
        ],
      }),
    });
    const result = spawnSync(
      process.execPath,
      [
        path.join(root, 'node_modules/remark-cli/cli.js'),
        notePath,
        '--frail',
        '--no-stdout',
        '--quiet',
      ],
      { cwd, encoding: 'utf8' },
    );
    assert.ifError(result.error);
    assert.equal(result.status, 1, `${status}: ${result.stdout}${result.stderr}`);
    const output = result.stdout + result.stderr;
    for (const target of [
      'guide.md',
      'missing.en.md',
      'live.cs',
      'missing.png',
      'missing-outside.png',
      'missing-reference.png',
    ]) {
      assert.ok(output.includes(target), `${status} missing ${target}: ${output}`);
    }
    assert.doesNotMatch(output, /removed\.cs/);
    assert.doesNotMatch(output, /retired\.en\.md/);
  }
});
