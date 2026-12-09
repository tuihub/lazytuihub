import {spawnSync} from 'node:child_process';
import {readFile} from 'node:fs/promises';

const roots = /^(?:src\/LazyTuiHub\.Desktop\/(?:Settings|Connection)\/|plugins\/[^/]+\/Gui\/)/;
const projects = /^(?:src\/LazyTuiHub\.(?:Desktop|Sdk\.Avalonia)|plugins\/[^/]+)\/[^/]+\.csproj$/;
const rules = [
    ['Business views use shared component templates', /<Control(?:Theme|Template)\b/g],
    ['Business views use semantic color resources', /#[\da-fA-F]{6}(?:[\da-fA-F]{2})?\b/g],
    ['Business views use typography classes', /\bFont(?:Size|Weight)\s*=/g],
    ['Business code does not branch on the selected design', /\b(?:if|switch)\s*\([^)]*\b(?:UniversalDesign|DesignSystem)\b[^)]*\)|\b(?:UniversalDesign|DesignSystem)\.\w+\s*(?:=>|:)|\b\w*[Dd]esign\w*\s+switch\b/g],
    ['View state uses MVVM notifications rather than reentry flags', /\bbool\s+(?:ready|restoring)\b/g],
];

try {
    const result = spawnSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], {encoding: 'utf8'});
    if (result.error) throw result.error;
    if (result.status !== 0) throw new Error(result.stderr.trim());
    let count = 0;
    const report = (file, text, index, message) => {
        console.error(`${file}:${text.slice(0, index).split('\n').length}: ${message}`);
        process.exitCode = 1;
    };
    for (const file of new Set(result.stdout.split('\0').filter(Boolean))) {
        if (!(roots.test(file) && /\.(?:axaml|cs)$/.test(file)) && !projects.test(file)) continue;
        let text;
        try { text = await readFile(file, 'utf8'); }
        catch (error) {
            if (error.code === 'ENOENT') continue;
            throw error;
        }
        count++;
        if (file.endsWith('.csproj')) {
            for (const match of text.matchAll(/<NoWarn[^>]*>[^<]*AVLN3001|<AvaloniaUseCompiledBindingsByDefault>\s*false/gi))
                report(file, text, match.index, 'GUI projects keep parameterless views and compiled binding diagnostics');
            continue;
        }
        for (const [message, pattern] of rules) {
            for (const match of text.matchAll(pattern)) report(file, text, match.index, message);
        }
        const lines = text.trimEnd().split('\n').length;
        const maximum = file.endsWith('.axaml.cs') ? 35 : file.endsWith('.axaml') ? 200 :
            file.endsWith('WorkspaceViewModel.cs') ? 220 : file.endsWith('ViewModel.cs') ? 180 : null;
        if (maximum && lines > maximum) report(file, text, 0, `${lines} lines exceeds the PRD limit of ${maximum}; split the view or state by responsibility`);
        if (file.endsWith('.axaml.cs')) {
            for (const match of text.matchAll(/\bSizeChanged\s*\+=|\bGetVisualDescendants\s*\(|\bChildren\.Add\s*\(|\btry\s*\{/g))
                report(file, text, match.index, 'Business code-behind keeps only view initialization and native UI forwarding');
        }
        if (file.endsWith('.axaml')) {
            for (const match of text.matchAll(/<(?:UserControl|DataTemplate)(?=[\s/>])[^>]*>/g)) {
                if (!/\bx:DataType\s*=/.test(match[0])) report(file, text, match.index, 'Views and DataTemplates declare x:DataType for compiled bindings');
            }
        }
    }
    if (!process.exitCode) console.log(`Desktop UI redlines passed (${count} source files). Review ordinary views against the 140-line target and complex views against the 200-line maximum.`);
} catch (error) {
    console.error(error.message);
    process.exitCode = 1;
}
