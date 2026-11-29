import {execFileSync} from 'node:child_process';
import {existsSync, mkdtempSync, rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join, relative, sep} from 'node:path';
import {fileURLToPath} from 'node:url';

const root = process.cwd();
const project = 'src/LazyTuiHub.Desktop.Mac/Native/WorkspaceUI.xcodeproj';

function output(command, args) {
    return execFileSync(command, args, {encoding: 'utf8', maxBuffer: Infinity});
}

function run(command, args) {
    execFileSync(command, args, {stdio: 'inherit'});
}

function sources() {
    return output('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard', '--', 'src', 'plugins', 'tests'])
        .split('\0').filter(file => file.endsWith('.swift') && !file.endsWith('.generated.swift') && existsSync(file));
}

function checkBuild(files, memoryReview) {
    const temp = mkdtempSync(join(tmpdir(), 'lazytuihub-swift-'));
    const schemes = memoryReview ? ['WorkspaceUI'] : ['WorkspaceUI', 'WorkspaceReview'];
    const flags = memoryReview ? ['OTHER_SWIFT_FLAGS=$(inherited) -strict-memory-safety'] : ['SWIFT_TREAT_WARNINGS_AS_ERRORS=YES'];
    const owned = new Set(files);
    let warningCount = 0;
    try {
        for (const scheme of schemes) {
            const bundle = join(temp, scheme + '.xcresult');
            run('xcodebuild', ['-quiet', '-project', project, '-scheme', scheme, '-configuration', 'Debug',
                '-destination', 'generic/platform=macOS', '-derivedDataPath', join(temp, 'derived'),
                '-resultBundlePath', bundle, ...flags, 'build']);
            if (memoryReview) continue;
            const results = JSON.parse(output('xcrun', ['xcresulttool', 'get', 'build-results', '--path', bundle, '--compact']));
            for (const {sourceURL, message} of results.warnings) {
                if (!sourceURL) continue;
                const file = relative(root, fileURLToPath(sourceURL));
                if (!owned.has(file)) continue;
                const params = new URLSearchParams(new URL(sourceURL).hash.slice(1));
                const line = Number(params.get('StartingLineNumber')) + 1;
                console.error(`${file}:${line}: ${message}`);
                warningCount++;
            }
        }
        if (warningCount) throw new Error(`${warningCount} Swift source warning(s) in the Xcode build results.`);
    } finally {
        rmSync(temp, {recursive: true, force: true});
    }
}

function lint(files, tests) {
    if (!files.length) return;
    const config = ['--config', '.swiftlint.yml'];
    if (tests) config.push('--config', 'tests/.swiftlint.yml');
    run('swiftlint', ['lint', '--strict', '--no-cache', ...config, ...files]);
}

function main(mode) {
    if (process.platform !== 'darwin') {
        console.log('Native Swift tooling runs on macOS.');
        return;
    }
    run('sh', ['src/LazyTuiHub.Desktop.Mac/check-xcode.sh']);
    const files = sources();
    if (mode === 'memory') return checkBuild(files, true);
    if (mode === 'format') return run('xcrun', ['swift-format', 'format', '--in-place', '--configuration', '.swift-format', ...files]);
    if (mode !== 'check') throw new Error('Expected check, format or memory.');
    checkBuild(files, false);
    const isTest = file => file.split(sep).some(part => part.toLowerCase() === 'tests');
    lint(files.filter(file => !isTest(file)), false);
    lint(files.filter(isTest), true);
    run('xcrun', ['swift-format', 'lint', '--strict', '--configuration', '.swift-format', ...files]);
}

try {
    main(process.argv[2]);
} catch (error) {
    console.error(error.message);
    process.exitCode = error.status || 1;
}
