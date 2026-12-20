import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { copyFile, mkdir, mkdtemp, readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { inflateRawSync } from 'node:zlib';

const sdkProject = resolve('src/LazyTuiHub.Sdk/LazyTuiHub.Sdk.csproj');
const hostProject = resolve('src/LazyTuiHub/LazyTuiHub.csproj');
const sdkVersion = '1.0.0';
const pluginId = 'lazytuihub.plugin.example.hello';
const pluginAssembly = 'LazyTuiHub.Plugin.Example.Hello';
const webEntrySource =
  "export function mount(container) {\n  container.textContent = 'Hello, world!';\n}\n";

const pluginCsproj = `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <PluginId>${pluginId}</PluginId>
    <Title>Example Hello</Title>
    <PluginVersion>1.0.0</PluginVersion>
  </PropertyGroup>
  <ItemGroup>
    <PluginEntryPoint Include="Server" Type="$(RootNamespace).HelloPlugin" />
    <PackageReference Include="LazyTuiHub.Sdk" Version="${sdkVersion}" />
  </ItemGroup>
</Project>
`;

const pluginSource = `using LazyTuiHub.Sdk;
using LazyTuiHub.Sdk.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace ${pluginAssembly};

public sealed class HelloPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        var db = registration.AddSqliteDatabase([
            MigrationStep.Sql("20261220_01_init", "CREATE TABLE greetings (id TEXT PRIMARY KEY, message TEXT NOT NULL);"),
        ]);
        registration.Services.AddSingleton(_ => new HelloStore(db, registration.Access));
        registration.Pages.Add(
            new DeclaredPage(
                "hello",
                "Hello",
                RequiredReadResource: new SpaceResourceAccess(PluginProject.Id, "greetings", AccessMode.Read)
            )
        );
        registration.AddCapabilities<HelloCapabilities>("hello");
    }
}

public sealed class HelloStore(PluginSqliteDatabase db, IPluginAccess access)
{
    public string ReadOrCreateGreeting()
    {
        db.Transaction(access, "greetings", AccessMode.Write, (conn, tx) =>
        {
            using var write = conn.CreateCommand();
            write.Transaction = tx;
            write.CommandText = "INSERT OR IGNORE INTO greetings(id, message) VALUES ('default', 'Hello, world!');";
            write.ExecuteNonQuery();
        });
        using var readConn = db.Open(access, "greetings", AccessMode.Read, "default");
        using var read = readConn.CreateCommand();
        read.CommandText = "SELECT message FROM greetings WHERE id = 'default';";
        return (string)read.ExecuteScalar()!;
    }
}

public sealed class HelloCapabilities(HelloStore store)
{
    [Capability("Return a greeting message.")]
    public GreetingResult Greet() => new(store.ReadOrCreateGreeting());
}

public sealed record GreetingResult(string Message);
`;

const portableHostConfig = [
  'workspace = "{AppDir}/workspace"',
  'urls = "http://127.0.0.1:5170"',
  '',
].join('\n');

function escapeXml(value) {
  return value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&apos;');
}

function dotnet(args, options = {}) {
  return execFileSync('dotnet', args, { encoding: 'utf8', stdio: 'inherit', ...options });
}

function dotnetCapture(args, options = {}) {
  return execFileSync('dotnet', args, {
    encoding: 'utf8',
    stdio: ['ignore', 'pipe', 'pipe'],
    ...options,
  });
}

function readZipEntries(buffer) {
  const minEocd = Math.max(0, buffer.length - 22 - 0xffff);
  let eocd = -1;
  for (let pos = buffer.length - 22; pos >= minEocd; pos--) {
    if (
      buffer.readUInt32LE(pos) === 0x06054b50 &&
      pos + 22 + buffer.readUInt16LE(pos + 20) === buffer.length
    ) {
      eocd = pos;
      break;
    }
  }
  assert.notEqual(eocd, -1, 'Invalid .nupkg archive: missing ZIP end-of-central-directory record.');

  const entryCount = buffer.readUInt16LE(eocd + 10);
  let pos = buffer.readUInt32LE(eocd + 16);
  const entries = new Map();

  for (let index = 0; index < entryCount; index++) {
    assert.equal(buffer.readUInt32LE(pos), 0x02014b50, 'Invalid ZIP central directory header.');
    const method = buffer.readUInt16LE(pos + 10);
    const compressedSize = buffer.readUInt32LE(pos + 20);
    const nameLength = buffer.readUInt16LE(pos + 28);
    const extraLength = buffer.readUInt16LE(pos + 30);
    const commentLength = buffer.readUInt16LE(pos + 32);
    const localOffset = buffer.readUInt32LE(pos + 42);
    const name = buffer
      .subarray(pos + 46, pos + 46 + nameLength)
      .toString('utf8')
      .replaceAll('\\', '/');
    pos += 46 + nameLength + extraLength + commentLength;

    entries.set(name, () => {
      assert.equal(
        buffer.readUInt32LE(localOffset),
        0x04034b50,
        `Invalid local header for ${name}.`,
      );
      const localNameLength = buffer.readUInt16LE(localOffset + 26);
      const localExtraLength = buffer.readUInt16LE(localOffset + 28);
      const start = localOffset + 30 + localNameLength + localExtraLength;
      const raw = buffer.subarray(start, start + compressedSize);
      if (method === 0) return raw;
      if (method === 8) return inflateRawSync(raw);
      throw new Error(`Unsupported ZIP compression method ${method} for ${name}.`);
    });
  }
  return entries;
}

function readLengthPrefixedEmbeddedJson(dllBytes, needle) {
  const marker = Buffer.from(needle, 'utf8');
  let searchFrom = 0;
  while (searchFrom < dllBytes.length) {
    const hit = dllBytes.indexOf(marker, searchFrom);
    if (hit === -1) break;
    const minStart = Math.max(4, hit - 512);
    for (let start = hit; start >= minStart; start--) {
      if (dllBytes[start] !== 0x7b) continue;
      const length = dllBytes.readUInt32LE(start - 4);
      if (length < hit - start + marker.length || start + length > dllBytes.length) continue;
      const candidate = dllBytes.subarray(start, start + length).toString('utf8');
      try {
        return JSON.parse(candidate);
      } catch {
        // Keep scanning for the length-prefixed manifest resource payload.
      }
    }
    searchFrom = hit + marker.length;
  }
  throw new Error(`Could not locate embedded JSON resource containing ${needle}.`);
}

function lengthPrefixed(buffer) {
  const prefix = Buffer.alloc(4);
  prefix.writeUInt32LE(buffer.length, 0);
  return Buffer.concat([prefix, buffer]);
}

function resolveGlobalPackagesDir() {
  const output = dotnetCapture(['nuget', 'locals', 'global-packages', '--list']);
  const match = /^global-packages:\s*(.+)$/m.exec(output);
  assert.ok(match?.[1], `Could not determine NuGet global-packages path from: ${output}`);
  return match[1].trim();
}

async function verifyNupkg(nupkgPath) {
  const entries = readZipEntries(await readFile(nupkgPath));
  for (const required of [
    'LazyTuiHub.Sdk.nuspec',
    'build/LazyTuiHub.Sdk.targets',
    'build/GeneratePluginDeclaration.cs',
    'buildTransitive/LazyTuiHub.Sdk.targets',
    'buildTransitive/GeneratePluginDeclaration.cs',
  ]) {
    assert.ok(entries.has(required), `Package ${nupkgPath} is missing ${required}.`);
  }

  const nuspec = entries.get('LazyTuiHub.Sdk.nuspec')().toString('utf8');
  const dependencyIds = [...nuspec.matchAll(/<dependency\b[^>]*\bid="([^"]+)"/gi)].map(
    (match) => match[1],
  );
  const internalDeps = dependencyIds.filter((id) => /^LazyTuiHub\./i.test(id));
  assert.deepEqual(
    internalDeps,
    [],
    `LazyTuiHub.Sdk .nuspec must not depend on LazyTuiHub.* packages; found: ${internalDeps.join(', ')}`,
  );
  assert.ok(
    dependencyIds.includes('Microsoft.Data.Sqlite'),
    'LazyTuiHub.Sdk .nuspec must declare Microsoft.Data.Sqlite dependency.',
  );
  assert.match(
    nuspec,
    /<frameworkReference\b[^>]*\bname="Microsoft\.AspNetCore\.App"/i,
    'LazyTuiHub.Sdk .nuspec must declare Microsoft.AspNetCore.App framework reference.',
  );
}

async function verifyCompiledPluginDll(dllPath) {
  const dllBytes = await readFile(dllPath);
  assert.ok(
    dllBytes.includes(Buffer.from('\0LazyTuiHub.plugin.json\0', 'utf8')),
    'Compiled plugin DLL is missing embedded resource LazyTuiHub.plugin.json.',
  );
  assert.ok(
    dllBytes.includes(Buffer.from('\0LazyTuiHub.WebUi/index.js\0', 'utf8')),
    'Compiled plugin DLL is missing embedded resource LazyTuiHub.WebUi/index.js.',
  );

  const manifest = readLengthPrefixedEmbeddedJson(dllBytes, `"${pluginId}"`);
  assert.equal(manifest.id, pluginId, 'Embedded plugin.json id mismatch.');
  assert.equal(
    manifest.webEntry,
    'index.js',
    'Embedded plugin.json must declare webEntry=index.js.',
  );
  assert.equal(
    manifest.entryPoints?.Server,
    `${pluginAssembly}.HelloPlugin`,
    'Embedded plugin.json Server entry point mismatch.',
  );

  const webPayload = lengthPrefixed(Buffer.from(webEntrySource, 'utf8'));
  assert.ok(
    dllBytes.includes(webPayload),
    'Compiled plugin DLL is missing exact embedded bytes for LazyTuiHub.WebUi/index.js.',
  );
}

async function main() {
  const tempRoot = await mkdtemp(join(tmpdir(), 'lazytuihub-sdk-verify-'));
  try {
    const feedDir = join(tempRoot, 'feed');
    const packagesDir = join(tempRoot, 'packages');
    const pluginRoot = join(tempRoot, 'external-plugin');
    const pluginDir = join(pluginRoot, pluginAssembly);
    const hostDir = join(tempRoot, 'portable-host');

    await mkdir(feedDir, { recursive: true });
    await mkdir(join(pluginDir, 'web', 'dist'), { recursive: true });

    console.log('1/4 Packing LazyTuiHub.Sdk and verifying .nupkg...');
    dotnet(['pack', sdkProject, '-c', 'Release', '-o', feedDir]);
    await verifyNupkg(join(feedDir, `LazyTuiHub.Sdk.${sdkVersion}.nupkg`));

    console.log('2/4 Building out-of-repo plugin against packed LazyTuiHub.Sdk...');
    const globalPackages = resolveGlobalPackagesDir();
    const nugetConfigPath = join(pluginRoot, 'nuget.config');
    const nugetConfig = `<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-sdk" value="${escapeXml(feedDir)}" />
    <add key="local-cache" value="${escapeXml(globalPackages)}" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local-sdk">
      <package pattern="LazyTuiHub.Sdk" />
    </packageSource>
    <packageSource key="local-cache">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
`;
    const csprojPath = join(pluginDir, `${pluginAssembly}.csproj`);
    await writeFile(nugetConfigPath, nugetConfig);
    await writeFile(csprojPath, pluginCsproj);
    await writeFile(join(pluginDir, 'HelloPlugin.cs'), pluginSource);
    await writeFile(join(pluginDir, 'web', 'dist', 'index.js'), webEntrySource);

    dotnet(['restore', csprojPath, '--configfile', nugetConfigPath, '--packages', packagesDir], {
      cwd: pluginDir,
    });
    dotnet(['build', csprojPath, '-c', 'Release', '--no-restore'], { cwd: pluginDir });

    const compiledDll = join(pluginDir, 'bin', 'Release', 'net10.0', `${pluginAssembly}.dll`);
    console.log('3/4 Verifying embedded manifest and web assets in compiled DLL...');
    await verifyCompiledPluginDll(compiledDll);

    console.log('4/4 Loading single DLL in portable host with zero config/workspace flags...');
    dotnet(['build', hostProject, '-c', 'Release', '-p:Distribution=portable', '-o', hostDir]);
    await writeFile(join(hostDir, 'config.toml'), portableHostConfig);

    const workspacePluginsDir = join(hostDir, 'workspace', 'plugins');
    const stagedPluginDir = join(workspacePluginsDir, pluginId);
    await mkdir(stagedPluginDir, { recursive: true });
    await copyFile(compiledDll, join(stagedPluginDir, `${pluginAssembly}.dll`));
    await writeFile(join(workspacePluginsDir, 'manifest.toml'), `["${pluginId}"]\n`);

    const stdout = dotnetCapture(
      [join(hostDir, 'LazyTuiHub.dll'), '--command', 'hello', '--action', 'greet'],
      { cwd: tempRoot },
    );
    const parsed = JSON.parse(stdout);
    assert.deepEqual(
      parsed,
      { message: 'Hello, world!' },
      `Unexpected CLI greeting payload: ${stdout}`,
    );

    const pluginDbPath = join(hostDir, 'workspace', 'plugin-data', pluginId, 'data.db');
    await readFile(pluginDbPath);

    console.log(
      'SDK NuGet E2E verification passed: {"message":"Hello, world!"} + isolated data.db',
    );
  } finally {
    await rm(tempRoot, { recursive: true, force: true });
  }
}

await main();
