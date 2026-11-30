import {execFile, execFileSync, spawn} from 'node:child_process';
import {once} from 'node:events';
import {mkdirSync, writeFileSync} from 'node:fs';
import {createServer} from 'node:http';
import {join} from 'node:path';
import {promisify} from 'node:util';

const [command, ...args] = process.argv.slice(2);
const library = [
    ['CLANNAD', '#163954', '#79c6df'],
    ['Dawn Chorus', '#43345f', '#ba96d5'],
    ['Dodge the Creeps'],
    ['Glass Harbor', '#815132', '#eeb970'],
    ['Letters from the Northern Observatory', '#304e44', '#9db389'],
    ['Quiet Planet', '#463c56', '#d49c85'],
];
const articles = [
    ['A native workspace', 'A look at the decisions behind a workspace for collecting articles and following authors.'],
    ['Reading a river through the seasons', 'Flood marks and photographs reveal how one riverbank changes across a year.'],
    ['Restoring a mountain observatory', 'The shutters open again after six winters of repairs.'],
    ['A cartographer’s notebook', 'What an unfinished map can tell us about the people who drew it.'],
    ['Field notes from the coast', 'Listening to the harbor at low tide.'],
    ['When a night train reaches the valley', 'The end of the line opens onto a quiet part of the valley.'],
];

function cover([title, background, ink]) {
    return `<svg xmlns="http://www.w3.org/2000/svg" width="240" height="360" viewBox="0 0 240 360">
        <rect width="240" height="360" fill="${background}"/><circle cx="158" cy="110" r="64" fill="${ink}"/>
        <path d="M0 216L66 146L130 210L192 166L240 215V282H0Z" fill="${ink}" opacity=".55"/>
        <text x="14" y="310" fill="white" font-family="Helvetica" font-size="18">${title.split(' ').slice(0,2).join(' ')}</text></svg>`;
}
function body(summary) {
    return `<p>${summary}</p>
        <p>We walked the same route at dawn and again before dusk. The light had changed, and details we missed on the way out were visible on the walk home.</p>
        <blockquote>The most revealing observations often come from returning to the same place.</blockquote>
        <p>The next entry brings together the notes, photographs and sketches from both journeys.</p>`;
}
function item([title, summary], i) {
    const date = new Date(Date.now() - 3600000 * (i + 1)).toUTCString();
    return `<item><guid isPermaLink="false">workspace-${i}</guid><title>${title}</title><pubDate>${date}</pubDate>
        <link>${origin}/articles/${i}</link><description><![CDATA[${body(summary)}]]></description></item>`;
}

const server = createServer((request, response) => {
    if (request.url === '/feed.xml') {
        response.writeHead(200, {'Content-Type': 'application/rss+xml'});
        response.end('<rss version="2.0"><channel><title>Workspace Journal</title>' + articles.map(item).join('') + '</channel></rss>');
        return;
    }
    const articlePath = /^\/articles\/(\d+)$/.exec(request.url);
    const article = articlePath && articles[Number(articlePath[1])];
    if (article) {
        response.writeHead(200, {'Content-Type': 'text/html; charset=utf-8'});
        response.end(`<!doctype html><html lang="en"><title>${article[0]}</title><article><h1>${article[0]}</h1>${body(article[1])}</article></html>`);
        return;
    }
    const picture = request.url.match(/^\/cover\/(\d+)$/);
    const game = picture && library[Number(picture[1])];
    if (game?.[1]) response.writeHead(200, {'Content-Type': 'image/svg+xml'}).end(cover(game));
    else response.writeHead(404).end();
});
server.listen(0, '127.0.0.1');
await once(server, 'listening');
const origin = 'http://127.0.0.1:' + server.address().port;
const output = process.env.WORKSPACE_REVIEW_OUTPUT;
const catalog = join(output, 'catalog.jsonl');
const env = {...process.env, Games__steam__Snapshot: catalog, WORKSPACE_REVIEW_FEED: origin + '/feed.xml'};
function cli(action, fields, account = false) {
    return execFileSync(command, [
        '--cli', '--database', args[args.indexOf('--database') + 1], '--Logging:LogLevel:Default', 'None',
        '--plugin-directory', args[args.indexOf('--plugin-directory') + 1],
        '--command', 'games', '--action', action, ...fields,
    ], {encoding: 'utf8', input: account ? 'offline-review\n' : '', env: account ? {...env, Review__OfflineAccount: 'true'} : env});
}
const games = (action, ...fields) => cli(action, fields);
try {
    const root = join(output, 'Library');
    const extra = Array.from({length: 36}, (_, i) => 'Studio collection ' + String(i + 1).padStart(2, '0'));
    for (const title of [...library.map(game => game[0]), ...extra]) mkdirSync(join(root, title), {recursive: true});
    const missingCover = join(root, 'Dodge the Creeps', 'Dodge the Creeps');
    writeFileSync(missingCover + '.exe', '');
    writeFileSync(missingCover + '.pck', 'GDPC');
    games('scan', '--scanner', 'folder', '--root', root);
    games('scan', '--scanner', 'discover', '--root', root);
    const entries = JSON.parse(games('list'));
    const snapshots = library.flatMap(([title, color], i) => color ? [{
        provider: 'steam', externalId: i === 0 ? '324160' : String(i + 1), title, url: origin + '/games/' + i, imageUrl: origin + '/cover/' + i,
        alternativeTitle: i === 0 ? 'クラナド' : null, releaseDate: i === 0 ? '2004-04-28' : '2024-06-19',
        developers: [i === 0 ? 'Key' : 'Field Studio'],
        description: i === 0 ? 'A visual novel about friendship and family.' : 'An illustrated travelogue through a changing landscape.',
    }] : []);
    writeFileSync(catalog, snapshots.map(record => JSON.stringify(record)).join('\n'));
    for (const record of snapshots) {
        const {id} = entries.find(game => game.title === record.title);
        games('link', '--game', id, '--provider', 'steam', '--source-id', record.externalId);
        if (record.title === 'CLANNAD') {
            games('edit-info', '--game', id, '--title', record.title, '--categories', '["Adventure","Exploration"]',
                '--fields', JSON.stringify({'Other title': '小镇家族'}));
        }
    }
    const account = JSON.parse(cli('bind', ['--provider', 'bangumi'], true));
    cli('sync', ['--connection', account.id], true);
    const desktopEnv = {...env, Review__OfflineAccount: 'true'};
    if (env.WORKSPACE_REVIEW_PREVIEW === '1') {
        const rss = (...action) => promisify(execFile)(command, ['--cli', '--database', join(output, 'workspace.db'),
            '--Logging:LogLevel:Default', 'None', '--command', 'rss', ...action], {env: desktopEnv});
        const {stdout} = await rss('--action', 'add', '--feed-url', origin + '/feed.xml', '--title', 'Workspace Journal');
        await rss('--action', 'refresh', '--name', JSON.parse(stdout).name);
        console.log('Preview workspace: ' + output);
    }
    const child = spawn(command, args, {stdio: 'inherit', env: desktopEnv});
    const [status] = await once(child, 'exit');
    process.exitCode = status ?? 1;
} finally {
    server.close();
}
