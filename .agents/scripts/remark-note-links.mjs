import {stat} from 'node:fs/promises';
import path from 'node:path';
import remarkValidateLinks from 'remark-validate-links';
import {parseFrontmatter} from './frontmatter.mjs';
import {isNotePath} from './remark-note-metadata.mjs';

const sourceAndConfigExtensions = new Set(['.cs', '.mjs', '.json', '.yml', '.props']);

function* nodes(tree) {
    yield tree;
    for (const child of tree.children ?? []) yield* nodes(child);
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
        if (metadata.status !== 'archived') return validate(tree, file);

        const historical = structuredClone(tree);
        const references = [...nodes(historical)];
        const imageDefinitions = new Set(references.filter(node => node.type === 'imageReference').map(node => node.identifier));
        const directory = path.dirname(path.resolve(file.cwd, file.path));
        for (const node of references) {
            if (node.type !== 'link' && (node.type !== 'definition' || imageDefinitions.has(node.identifier))) continue;
            if (!node.url || /^(?:[a-z][a-z\d+.-]*:|[/#])/i.test(node.url)) continue;
            const target = path.resolve(directory, node.url.split(/[?#]/, 1)[0]);
            if (path.basename(target) !== '.swift-format' && !sourceAndConfigExtensions.has(path.extname(target).toLowerCase())) continue;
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
