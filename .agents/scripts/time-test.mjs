import {spawn, spawnSync} from 'node:child_process';
import {once} from 'node:events';
import {constants} from 'node:os';

const [command, ...args] = process.argv.slice(2);
const separator = args.indexOf('--task-args');
if (!command || separator === -1) throw new Error('Expected a test command followed by --task-args.');
const taskArgs = args.slice(separator + 1);
const task = process.env.MISE_TASK_NAME;
const seconds = new Intl.NumberFormat('en', {style: 'unit', unit: 'second', unitDisplay: 'long'});

function intervalSincePreviousRun(start) {
    const history = spawnSync('mise', ['tasks', 'history', task, '--json'], {
        encoding: 'utf8',
        stdio: ['ignore', 'pipe', 'ignore'],
    });
    if (history.status !== 0) return 'The interval since the previous run is unavailable.';
    let previousEnd;
    for (const run of JSON.parse(history.stdout)) {
        if (!['ok', 'failed', 'cancelled'].includes(run.status)) continue;
        if (run.args.length !== taskArgs.length || run.args.some((arg, i) => arg !== taskArgs[i])) continue;
        const end = Date.parse(run.started_at) + run.duration_ms;
        if (end <= start && (previousEnd === undefined || end > previousEnd)) previousEnd = end;
    }
    return previousEnd === undefined
        ? 'No previous run with the same arguments was found in the task history.'
        : `The previous run with the same arguments finished ${seconds.format((start - previousEnd) / 1000)} before this run started.`;
}

const start = Date.now();
const timer = performance.now();
const child = spawn(command, [...args.slice(0, separator), ...taskArgs], {stdio: 'inherit'});
const interrupt = () => child.kill('SIGINT');
const terminate = () => child.kill('SIGTERM');
process.on('SIGINT', interrupt);
process.on('SIGTERM', terminate);
try {
    const [status, signal] = await once(child, 'close');
    process.exitCode = status ?? 128 + constants.signals[signal];
} catch (error) {
    console.error(error.message);
    process.exitCode = error.code === 'ENOENT' ? 127 : 1;
} finally {
    process.off('SIGINT', interrupt);
    process.off('SIGTERM', terminate);
}

console.error(`Test task "${task}" ran for ${seconds.format((performance.now() - timer) / 1000)}.`);
try {
    console.error(intervalSincePreviousRun(start));
} catch {
    console.error('The interval since the previous run is unavailable.');
}
