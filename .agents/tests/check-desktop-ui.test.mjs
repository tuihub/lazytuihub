import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {mkdtemp, mkdir, rm, writeFile} from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';

const script = fileURLToPath(new URL('../scripts/check-desktop-ui.mjs', import.meta.url));

test('desktop redlines inspect current business views without constraining the shared library', async t => {
    const cwd = await mkdtemp(path.join(os.tmpdir(), 'desktop redlines '));
    t.after(() => rm(cwd, {recursive: true, force: true}));
    assert.equal(spawnSync('git', ['init', '--quiet'], {cwd}).status, 0);
    const write = async (file, content) => {
        await mkdir(path.dirname(path.join(cwd, file)), {recursive: true});
        await writeFile(path.join(cwd, file), content);
    };
    const run = () => spawnSync(process.execPath, [script], {cwd, encoding: 'utf8'});
    await write('src/LazyTuiHub.UniversalUi/Themes/Controls.axaml', '<ControlTheme><TextBlock FontSize="14" Foreground="#112233" /></ControlTheme>');
    await write('plugins/Example/Gui/ReaderView.axaml', '<UserControl x:DataType="vm:ReaderViewModel"><UserControl.DataTemplates><DataTemplate x:DataType="vm:Article"><TextBlock Classes="body" /></DataTemplate></UserControl.DataTemplates></UserControl>');
    await write('src/LazyTuiHub.Desktop/Settings/AppearanceViewModel.cs', 'public DesignSystem Design { get; set; }');
    assert.equal(run().status, 0);

    await write('plugins/Example/Gui/ReaderView.axaml', '<UserControl>\n<ControlTemplate><TextBlock FontSize="14" Foreground="#112233" /></ControlTemplate>\n<DataTemplate />\n</UserControl>');
    await write('src/LazyTuiHub.Desktop/Connection/ConnectionView.axaml.cs', 'private bool restoring;\nSizeChanged += (_, _) => Children.Add(new TextBox());');
    await write('plugins/Example/Gui/ReaderViewModel.cs', 'if (design == UniversalDesign.Material) {}');
    await write('plugins/Example/Example.csproj', '<Project><NoWarn>$(NoWarn);AVLN3001</NoWarn></Project>');
    const rejected = run();
    assert.equal(rejected.status, 1);
    for (const message of ['ReaderView.axaml:2', 'shared component templates', 'semantic color resources', 'typography classes', 'declare x:DataType', 'reentry flags', 'code-behind', 'does not branch', 'compiled binding diagnostics']) assert.ok(rejected.stderr.includes(message), rejected.stderr);
    assert.ok(!rejected.stderr.includes('src/LazyTuiHub.UniversalUi'), rejected.stderr);
});
