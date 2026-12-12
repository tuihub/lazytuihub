const FORBIDDEN_TAGS = new Set([
  'script',
  'style',
  'iframe',
  'object',
  'embed',
  'form',
  'svg',
  'math',
  'noscript',
  'template',
  'link',
  'meta',
  'base',
  'input',
  'button',
  'select',
  'textarea',
  'option',
  'optgroup',
  'audio',
  'video',
  'source',
  'track',
  'canvas',
  'applet',
  'frame',
  'frameset',
  'head',
  'title',
]);

const ALLOWED_TAGS = new Set([
  'h1',
  'h2',
  'h3',
  'h4',
  'h5',
  'h6',
  'p',
  'div',
  'section',
  'article',
  'header',
  'footer',
  'main',
  'aside',
  'br',
  'hr',
  'ul',
  'ol',
  'li',
  'dl',
  'dt',
  'dd',
  'a',
  'strong',
  'b',
  'em',
  'i',
  'u',
  's',
  'del',
  'ins',
  'mark',
  'small',
  'sub',
  'sup',
  'span',
  'abbr',
  'cite',
  'q',
  'time',
  'kbd',
  'samp',
  'var',
  'blockquote',
  'pre',
  'code',
  'figure',
  'figcaption',
  'img',
  'table',
  'thead',
  'tbody',
  'tfoot',
  'tr',
  'th',
  'td',
  'caption',
  'colgroup',
  'col',
  'details',
  'summary',
]);

const BLOCK_TAGS_FOR_EXCERPT = 'p,div,br,li,blockquote,h1,h2,h3,h4,h5,h6,tr,pre';
const ACTIVE_TAGS_SELECTOR =
  'script,style,iframe,object,embed,form,svg,math,noscript,template,link,meta,base';

function stripControlChars(input: string): string {
  let result = '';
  for (let index = 0; index < input.length; index += 1) {
    const code = input.charCodeAt(index);
    if (code >= 0x20 && code !== 0x7f) {
      result += input[index];
    }
  }
  return result;
}

function resolveSafeUrl(
  rawUrl: string | null | undefined,
  baseUrl: string | undefined,
  allowedProtocols: ReadonlySet<string>,
): string | null {
  if (!rawUrl) {
    return null;
  }
  const trimmed = rawUrl.trim();
  if (trimmed.length === 0) {
    return null;
  }
  // Reject control characters or whitespace-obfuscated schemes.
  const normalized = stripControlChars(trimmed);
  try {
    const resolved = baseUrl ? new URL(normalized, baseUrl) : new URL(normalized);
    if (!allowedProtocols.has(resolved.protocol)) {
      return null;
    }
    return resolved.href;
  } catch {
    return null;
  }
}

const HTTP_PROTOCOLS = new Set(['http:', 'https:']);
const LINK_PROTOCOLS = new Set(['http:', 'https:', 'mailto:']);

export function isSafeExternalUrl(rawUrl: string | null | undefined): string | null {
  return resolveSafeUrl(rawUrl, undefined, HTTP_PROTOCOLS);
}

function sanitizePositiveInt(raw: string | null): string | null {
  if (!raw) {
    return null;
  }
  const value = Number.parseInt(raw.trim(), 10);
  if (!Number.isFinite(value) || value <= 0 || value > 10000) {
    return null;
  }
  return String(value);
}

function sanitizeNode(
  node: Node,
  targetDoc: Document,
  baseUrl: string | undefined,
): Node | DocumentFragment | null {
  if (node.nodeType === Node.TEXT_NODE) {
    return targetDoc.createTextNode(node.textContent ?? '');
  }

  if (node.nodeType !== Node.ELEMENT_NODE) {
    return null;
  }

  const element = node as Element;
  const tag = element.tagName.toLowerCase();

  if (FORBIDDEN_TAGS.has(tag)) {
    return null;
  }

  if (!ALLOWED_TAGS.has(tag)) {
    // Preserve readable inner content of unknown non-dangerous wrapper tags (e.g. <picture>, <font>).
    const fragment = targetDoc.createDocumentFragment();
    for (const child of Array.from(element.childNodes)) {
      const sanitizedChild = sanitizeNode(child, targetDoc, baseUrl);
      if (sanitizedChild) {
        fragment.appendChild(sanitizedChild);
      }
    }
    return fragment;
  }

  if (tag === 'img') {
    const safeSrc = resolveSafeUrl(element.getAttribute('src'), baseUrl, HTTP_PROTOCOLS);
    if (!safeSrc) {
      const altText = element.getAttribute('alt')?.trim();
      return altText ? targetDoc.createTextNode(altText) : null;
    }
    const img = targetDoc.createElement('img');
    img.setAttribute('src', safeSrc);
    const alt = element.getAttribute('alt') ?? '';
    img.setAttribute('alt', alt);
    const title = element.getAttribute('title');
    if (title) {
      img.setAttribute('title', title);
    }
    const width = sanitizePositiveInt(element.getAttribute('width'));
    const height = sanitizePositiveInt(element.getAttribute('height'));
    if (width) {
      img.setAttribute('width', width);
    }
    if (height) {
      img.setAttribute('height', height);
    }
    img.setAttribute('loading', 'lazy');
    img.setAttribute('decoding', 'async');
    img.setAttribute('referrerpolicy', 'no-referrer');
    return img;
  }

  const clean = targetDoc.createElement(tag);

  if (tag === 'a') {
    const safeHref = resolveSafeUrl(element.getAttribute('href'), baseUrl, LINK_PROTOCOLS);
    if (safeHref) {
      clean.setAttribute('href', safeHref);
      clean.setAttribute('target', '_blank');
      clean.setAttribute('rel', 'noopener noreferrer');
      clean.setAttribute('title', element.getAttribute('title') || safeHref);
    }
  } else if (tag === 'th' || tag === 'td') {
    const colspan = sanitizePositiveInt(element.getAttribute('colspan'));
    const rowspan = sanitizePositiveInt(element.getAttribute('rowspan'));
    if (colspan) {
      clean.setAttribute('colspan', colspan);
    }
    if (rowspan) {
      clean.setAttribute('rowspan', rowspan);
    }
  } else if (tag === 'ol') {
    const start = sanitizePositiveInt(element.getAttribute('start'));
    if (start) {
      clean.setAttribute('start', start);
    }
  } else if (tag === 'blockquote' || tag === 'q') {
    const cite = resolveSafeUrl(element.getAttribute('cite'), baseUrl, HTTP_PROTOCOLS);
    if (cite) {
      clean.setAttribute('cite', cite);
    }
  } else if (tag === 'abbr') {
    const title = element.getAttribute('title');
    if (title) {
      clean.setAttribute('title', title);
    }
  } else if (tag === 'time') {
    const datetime = element.getAttribute('datetime');
    if (datetime) {
      clean.setAttribute('datetime', datetime);
    }
  }

  for (const child of Array.from(element.childNodes)) {
    const sanitizedChild = sanitizeNode(child, targetDoc, baseUrl);
    if (sanitizedChild) {
      clean.appendChild(sanitizedChild);
    }
  }

  // Unwrap links that had unsafe/missing hrefs so they render as plain text.
  if (tag === 'a' && !clean.hasAttribute('href')) {
    const fragment = targetDoc.createDocumentFragment();
    while (clean.firstChild) {
      fragment.appendChild(clean.firstChild);
    }
    return fragment;
  }

  return clean;
}

function looksLikeHtml(content: string): boolean {
  return /<[a-z!/][^>]*>/i.test(content);
}

/**
 * Sanitizes untrusted article HTML into a safe DocumentFragment for the target document
 * using browser-native DOMParser and a strict element/attribute whitelist.
 * Strips scripts, styles, iframes, embeds, forms, SVGs, event handlers, inline styles, and unsafe URLs.
 */
export function sanitizeArticleToFragment(
  rawContent: string,
  baseUrl?: string,
  targetDoc: Document = document,
): DocumentFragment {
  const fragment = targetDoc.createDocumentFragment();
  const trimmed = rawContent.trim();
  if (trimmed.length === 0) {
    return fragment;
  }

  const safeBase = isSafeExternalUrl(baseUrl) ?? undefined;

  if (!looksLikeHtml(trimmed)) {
    const paragraphs = trimmed.split(/\r?\n\s*\r?\n/);
    for (const block of paragraphs) {
      const p = targetDoc.createElement('p');
      const lines = block.split(/\r?\n/);
      lines.forEach((line, index) => {
        if (index > 0) {
          p.appendChild(targetDoc.createElement('br'));
        }
        p.appendChild(targetDoc.createTextNode(line));
      });
      fragment.appendChild(p);
    }
    return fragment;
  }

  const parser = new DOMParser();
  const parsed = parser.parseFromString(trimmed, 'text/html');
  for (const child of Array.from(parsed.body.childNodes)) {
    const sanitized = sanitizeNode(child, targetDoc, safeBase);
    if (sanitized) {
      fragment.appendChild(sanitized);
    }
  }

  return fragment;
}

/**
 * Sanitizes untrusted article HTML into a clean HTML string (useful for tests or inspection).
 */
export function sanitizeArticleHtml(rawContent: string, baseUrl?: string): string {
  const outputDoc = document.implementation.createHTMLDocument('');
  outputDoc.body.appendChild(sanitizeArticleToFragment(rawContent, baseUrl, outputDoc));
  return outputDoc.body.innerHTML;
}

/**
 * Extracts a clean plain-text excerpt from untrusted HTML for the article stream preview.
 */
export function extractPlainExcerpt(rawContent: string, maxLength = 220): string {
  const trimmed = rawContent.trim();
  if (trimmed.length === 0) {
    return '';
  }

  let plain: string;
  if (!looksLikeHtml(trimmed)) {
    plain = trimmed;
  } else {
    const parser = new DOMParser();
    const doc = parser.parseFromString(trimmed, 'text/html');
    for (const node of Array.from(doc.querySelectorAll(ACTIVE_TAGS_SELECTOR))) {
      node.remove();
    }
    for (const block of Array.from(doc.querySelectorAll(BLOCK_TAGS_FOR_EXCERPT))) {
      block.appendChild(doc.createTextNode(' '));
    }
    plain = doc.body.textContent ?? '';
  }

  const collapsed = plain.replaceAll(/\s+/g, ' ').trim();
  if (collapsed.length <= maxLength) {
    return collapsed;
  }
  return `${collapsed.slice(0, maxLength).trimEnd()}…`;
}
