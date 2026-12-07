import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {mkdtemp, mkdir, readFile, rm, writeFile} from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {remark} from 'remark';
import remarkFrontmatter from 'remark-frontmatter';
import remarkNoteLinks from '../scripts/remark-note-links.mjs';

const root = fileURLToPath(new URL('../../', import.meta.url));
const options = {repository: false, urlConfig: {headingPrefix: '#', lines: true}};
const processor = remark().use(remarkFrontmatter).use(remarkNoteLinks, options);
const notePath = '.agents/notes/2026-12-07-archive.en.md';
const note = (status, content) => `---\nstatus: ${status}\ncategory: repository\n---\n\n# Decision\n\n${content}\n`;

async function fixture(t, files) {
    const cwd = await mkdtemp(path.join(os.tmpdir(), 'archived note links '));
    t.after(() => rm(cwd, {recursive: true, force: true}));
    for (const [name, content] of Object.entries(files)) {
        const destination = path.join(cwd, name);
        await mkdir(path.dirname(destination), {recursive: true});
        await writeFile(destination, content);
    }
    return cwd;
}

async function lint(cwd, relative = notePath) {
    const file = path.join(cwd, relative);
    return processor.process({cwd, path: file, value: await readFile(file, 'utf8')});
}

test('archived notes preserve removed source and config references without rewriting their contents', async (t) => {
    const source = note('archived', '[Source](../../removed.cs), [Rules](../../removed.yml) and [Config][config].\n\n[config]: ../../.swift-format');
    const cwd = await fixture(t, {[notePath]: source});
    const result = await lint(cwd);
    assert.equal(result.messages.length, 0, result.messages.join('\n'));
    assert.match(String(result), /removed\.cs/);
    assert.match(String(result), /\.swift-format/);
    assert.equal(await readFile(path.join(cwd, notePath), 'utf8'), source);
});

test('active and partially superseded notes, rejected notes and ordinary docs retain source validation', async (t) => {
    const cwd = await fixture(t, {[notePath]: ''});
    for (const status of ['proposed', 'implemented', 'superseded', 'rejected']) {
        await writeFile(path.join(cwd, notePath), note(status, '[Source](../../removed.cs)'));
        const result = await lint(cwd);
        assert.ok(result.messages.some(message => message.ruleId === 'missing-file'), status);
    }
    await writeFile(path.join(cwd, 'guide.md'), note('archived', '[Source](removed.cs)'));
    const result = await lint(cwd, 'guide.md');
    assert.ok(result.messages.some(message => message.ruleId === 'missing-file'));
});

test('archived notes still check Markdown targets, images and existing target headings in the CLI', async (t) => {
    const cwd = await fixture(t, {
        [notePath]: note('archived', '[Old](../../removed.cs) [Document](../../guide.md#absent) [Note](missing.en.md) [Live](../../live.cs#absent) [Screenshot](missing-linked.png) [Design](missing-design.pdf) [Drawing][drawing] ![Direct](missing.png) ![Reference][image]\n\n[drawing]: missing-drawing.pdf\n[image]: missing-reference.png'),
        'guide.md': '# Guide\n',
        'live.cs': '# Live\n',
        '.remarkrc.json': JSON.stringify({plugins: [
            path.join(root, 'node_modules/remark-frontmatter/index.js'),
            [path.join(root, '.agents/scripts/remark-note-links.mjs'), options],
        ]}),
    });
    const result = spawnSync(process.execPath, [path.join(root, 'node_modules/remark-cli/cli.js'), notePath, '--frail', '--no-stdout', '--quiet'], {cwd, encoding: 'utf8'});
    assert.ifError(result.error);
    assert.equal(result.status, 1, result.stdout + result.stderr);
    const output = result.stdout + result.stderr;
    for (const target of ['guide.md', 'missing.en.md', 'live.cs', 'missing-linked.png', 'missing-design.pdf', 'missing-drawing.pdf', 'missing.png', 'missing-reference.png']) {
        assert.ok(output.includes(target), output);
    }
    assert.doesNotMatch(output, /removed\.cs/);
});
