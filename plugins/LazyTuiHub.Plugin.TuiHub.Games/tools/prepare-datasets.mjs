import { mkdir, mkdtemp, readFile, rename, rm, stat, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const site = new URL("https://tuihub.github.io/tuihub-datasets/");
const cache = fileURLToPath(new URL("../.local/datasets/", import.meta.url));

async function download(name, build) {
  const url = new URL(name, site);
  if (build) url.searchParams.set("build", build);
  const response = await fetch(url, {
    headers: { "User-Agent": "Mozilla/5.0 (compatible; LazyTuiHub/1.0; +https://github.com/tuihub/lazytuihub)" },
  });
  if (!response.ok) throw new Error(`HTTP ${response.status} downloading ${url}`);
  return response;
}

async function latestBuild() {
  const { buildNumber } = await (await download("build.json")).json();
  if (typeof buildNumber !== "string" || !/^\d+$/.test(buildNumber))
    throw new Error(`Invalid buildNumber in ${new URL("build.json", site)}`);
  return buildNumber;
}

async function prepare() {
  await mkdir(cache, { recursive: true });
  for (;;) {
    const build = await latestBuild();
    const destination = join(cache, build);
    if ((await stat(destination, { throwIfNoEntry: false }))?.isDirectory()) return build;
    const staging = await mkdtemp(join(cache, ".download-"));
    try {
      for (const [name, field] of [["game_detection_rules.json", "engines"], ["game_id_list.json", "entries"]]) {
        const bytes = Buffer.from(await (await download(name, build)).arrayBuffer());
        if (!Array.isArray(JSON.parse(bytes)[field])) throw new Error(`Missing ${field} in ${name}`);
        await writeFile(join(staging, name), bytes);
      }
      if (await latestBuild() !== build) continue;
      try {
        await rename(staging, destination);
      } catch (error) {
        // A parallel MSBuild may have published the same complete directory first.
        if (!(await stat(destination, { throwIfNoEntry: false }))?.isDirectory()) throw error;
      }
      return build;
    } finally {
      await rm(staging, { recursive: true, force: true });
    }
  }
}

const build = await prepare();
const selector = join(cache, "current.props");
const selection = `<Project><PropertyGroup><GameDatasetDirectory>$(MSBuildThisFileDirectory)${build}</GameDatasetDirectory></PropertyGroup></Project>\n`;
const previous = await readFile(selector, "utf8").catch(error => {
  if (error.code !== "ENOENT") throw error;
});
if (previous !== selection) {
  const staging = await mkdtemp(join(cache, ".select-"));
  try {
    const next = join(staging, "current.props");
    await writeFile(next, selection);
    await rename(next, selector);
  } finally {
    await rm(staging, {recursive: true, force: true});
  }
}
console.log(`Selected Games dataset publication ${build}.`);
