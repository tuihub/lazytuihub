import { stat } from 'node:fs/promises';
import path from 'node:path';
import remarkValidateLinks from 'remark-validate-links';
import { parseFrontmatter } from './frontmatter.mjs';
import { isNotePath } from './remark-note-metadata.mjs';

const historicalStatuses = new Set(['archived', 'rejected']);

function* nodes(tree) {
  yield tree;
  for (const child of tree.children ?? []) yield* nodes(child);
}

function isOutsideDirectory(directory, target) {
  const relative = path.relative(directory, target);
  return relative === '..' || relative.startsWith(`..${path.sep}`) || path.isAbsolute(relative);
}

export default function remarkNoteLinks(options, fileSet) {
  const validate = remarkValidateLinks(options, fileSet);
  return async function checkNoteLinks(tree, file) {
    if (!file.path || !isNotePath(file.path, file.cwd)) return validate(tree, file);
    let metadata;
    try {
      metadata = parseFrontmatter(String(file), tree).meta;
    } catch {
      return validate(tree, file);
    }
    if (!historicalStatuses.has(metadata.status)) return validate(tree, file);

    const historical = structuredClone(tree);
    const references = [...nodes(historical)];
    const imageDefinitions = new Set(
      references.filter((node) => node.type === 'imageReference').map((node) => node.identifier),
    );
    const notesDirectory = path.resolve(file.cwd, '.agents/notes');
    const directory = path.dirname(path.resolve(file.cwd, file.path));
    for (const node of references) {
      if (
        node.type !== 'link' &&
        (node.type !== 'definition' || imageDefinitions.has(node.identifier))
      ) {
        continue;
      }
      if (!node.url || /^(?:[a-z][a-z\d+.-]*:|[/#])/i.test(node.url)) continue;
      const rawTarget = node.url.split(/[?#]/, 1)[0];
      if (!rawTarget) continue;
      const target = path.resolve(directory, rawTarget);
      if (!isOutsideDirectory(notesDirectory, target)) continue;
      try {
        await stat(target);
      } catch (error) {
        if (error.code !== 'ENOENT') throw error;
        node.url = '';
      }
    }
    return validate(historical, file);
  };
}
