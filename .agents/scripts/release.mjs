import {execFileSync} from 'node:child_process';
import {cp, mkdir, mkdtempDisposable, rename} from 'node:fs/promises';
import {join, resolve} from 'node:path';

const host = 'src/LazyTuiHub/LazyTuiHub.csproj';
const client = 'src/LazyTuiHub.Cli/LazyTuiHub.Cli.csproj';

function dotnet(...args) {
    execFileSync('dotnet', args, {stdio: 'inherit'});
}

export function publishHost(rid, directory) {
    // The host ships managed plugins from their portable Release builds.
    dotnet('build', host, '-c', 'Release');
    dotnet('publish', host, '-c', 'Release', '-r', rid, '--self-contained', '-o', directory);
}

async function release() {
    const [requested, ...extra] = process.argv.slice(2);
    const rid = requested ?? execFileSync('dotnet', ['msbuild', host, '-getProperty:NETCoreSdkPortableRuntimeIdentifier'], {encoding: 'utf8'}).trim();
    if (extra.length || !/^[a-z0-9][a-z0-9.-]*$/i.test(rid)) throw new Error('Usage: mise -E production run release [runtime-identifier]');

    const root = resolve('.local/release');
    await mkdir(root, {recursive: true});
    await using stage = await mkdtempDisposable(join(root, '.publish-'));
    const output = join(stage.path, 'release');
    const mac = rid.startsWith('osx-');
    if (mac) {
        const properties = ['-p:MacDesktopBuild=true', '-p:Configuration=Release', `-p:RuntimeIdentifier=${rid}`];
        dotnet('publish', host, ...properties, '--self-contained');
        const target = execFileSync('dotnet', ['msbuild', host, ...properties, '-getProperty:TargetDir'], {encoding: 'utf8'}).trim();
        await cp(join(target, 'LazyTuiHub.app'), join(output, 'LazyTuiHub.app'), {recursive: true, verbatimSymlinks: true});
    } else {
        publishHost(rid, join(output, 'host'));
    }
    dotnet('publish', client, '-c', 'Release', '-r', rid, '--self-contained', '-o', join(output, 'cli'));

    const destination = join(root, rid);
    const previous = join(stage.path, 'previous');
    let replaced = false;
    try {
        await rename(destination, previous);
        replaced = true;
    } catch (error) {
        if (error.code !== 'ENOENT') throw error;
    }
    try {
        await rename(output, destination);
    } catch (error) {
        if (replaced) await rename(previous, destination);
        throw error;
    }
    console.log(destination);
}

if (import.meta.main) await release();
