import {spawn} from 'node:child_process';
import {once} from 'node:events';
import {createServer} from 'node:http';

// Serve a real feed to the product's HTTP node without depending on an external publisher.
const server = createServer((_request, response) => {
    response.setHeader('Content-Type', 'application/rss+xml');
    response.end(`<rss version="2.0"><channel><title>Workspace Journal</title><item>
        <guid isPermaLink="false">native-reader-1</guid><title>A native workspace</title>
        <description>The reader loaded this article through the RSS workflow.</description>
        </item></channel></rss>`);
});
server.listen(0, '127.0.0.1');
await once(server, 'listening');
try {
    const [command, ...args] = process.argv.slice(2);
    const child = spawn(command, args, {
        stdio: 'inherit',
        env: {...process.env, WORKSPACE_REVIEW_FEED: `http://127.0.0.1:${server.address().port}/feed.xml`},
    });
    const [status] = await once(child, 'exit');
    process.exitCode = status ?? 1;
} finally {
    server.close();
}
