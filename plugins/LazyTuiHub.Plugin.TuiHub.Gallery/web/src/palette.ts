import type { GalleryMessageId } from './i18n';

export const GRID_EDGE = 5;
export const GRID_CELL_COUNT = GRID_EDGE * GRID_EDGE;
export const WILDCARD_TOKEN = '.';
export const EMPTY_COLOR_GRID = WILDCARD_TOKEN.repeat(GRID_CELL_COUNT);

export type SemanticColorGroup = 'achromatic' | 'chromatic' | 'special';

export interface SemanticColorSwatch {
  readonly id: number;
  readonly token: string;
  readonly hex: string;
  readonly group: SemanticColorGroup;
  readonly labelKey: GalleryMessageId;
  readonly isLight: boolean;
}

export const SEMANTIC_PALETTE: readonly SemanticColorSwatch[] = [
  {
    id: 0,
    token: '0',
    hex: '#141414',
    group: 'achromatic',
    labelKey: 'gallery.color.black',
    isLight: false,
  },
  {
    id: 1,
    token: '1',
    hex: '#52525B',
    group: 'achromatic',
    labelKey: 'gallery.color.darkGray',
    isLight: false,
  },
  {
    id: 2,
    token: '2',
    hex: '#A1A1AA',
    group: 'achromatic',
    labelKey: 'gallery.color.lightGray',
    isLight: true,
  },
  {
    id: 3,
    token: '3',
    hex: '#FAFAFA',
    group: 'achromatic',
    labelKey: 'gallery.color.white',
    isLight: true,
  },
  {
    id: 4,
    token: '4',
    hex: '#E53935',
    group: 'chromatic',
    labelKey: 'gallery.color.red',
    isLight: false,
  },
  {
    id: 5,
    token: '5',
    hex: '#8E2430',
    group: 'chromatic',
    labelKey: 'gallery.color.crimson',
    isLight: false,
  },
  {
    id: 6,
    token: '6',
    hex: '#F57C00',
    group: 'chromatic',
    labelKey: 'gallery.color.orange',
    isLight: false,
  },
  {
    id: 7,
    token: '7',
    hex: '#FDD835',
    group: 'chromatic',
    labelKey: 'gallery.color.yellow',
    isLight: true,
  },
  {
    id: 8,
    token: '8',
    hex: '#8BC34A',
    group: 'chromatic',
    labelKey: 'gallery.color.lime',
    isLight: true,
  },
  {
    id: 9,
    token: '9',
    hex: '#2E7D32',
    group: 'chromatic',
    labelKey: 'gallery.color.green',
    isLight: false,
  },
  {
    id: 10,
    token: 'a',
    hex: '#00ACC1',
    group: 'chromatic',
    labelKey: 'gallery.color.cyan',
    isLight: false,
  },
  {
    id: 11,
    token: 'b',
    hex: '#29B6F6',
    group: 'chromatic',
    labelKey: 'gallery.color.skyBlue',
    isLight: true,
  },
  {
    id: 12,
    token: 'c',
    hex: '#1E3A8A',
    group: 'chromatic',
    labelKey: 'gallery.color.indigo',
    isLight: false,
  },
  {
    id: 13,
    token: 'd',
    hex: '#7E57C2',
    group: 'chromatic',
    labelKey: 'gallery.color.purple',
    isLight: false,
  },
  {
    id: 14,
    token: 'e',
    hex: '#D81B60',
    group: 'chromatic',
    labelKey: 'gallery.color.magenta',
    isLight: false,
  },
  {
    id: 15,
    token: 'f',
    hex: '#F48FB1',
    group: 'chromatic',
    labelKey: 'gallery.color.pink',
    isLight: true,
  },
  {
    id: 16,
    token: 'g',
    hex: '#F3CFB6',
    group: 'special',
    labelKey: 'gallery.color.skin',
    isLight: true,
  },
  {
    id: 17,
    token: 'h',
    hex: '#795548',
    group: 'special',
    labelKey: 'gallery.color.brown',
    isLight: false,
  },
];

const TOKEN_TO_ID = new Map<string, number>(
  SEMANTIC_PALETTE.map((swatch) => [swatch.token, swatch.id]),
);

export function createEmptyCells(): (number | null)[] {
  return Array.from({ length: GRID_CELL_COUNT }, () => null);
}

export function decodeColorGrid(raw: string | null | undefined): (number | null)[] {
  if (!raw) {
    return createEmptyCells();
  }
  const trimmed = raw.trim().toLowerCase();
  if (trimmed.length !== GRID_CELL_COUNT) {
    return createEmptyCells();
  }
  const cells: (number | null)[] = new Array<number | null>(GRID_CELL_COUNT);
  for (let i = 0; i < GRID_CELL_COUNT; i++) {
    const ch = trimmed[i] ?? WILDCARD_TOKEN;
    if (ch === '.' || ch === '-') {
      cells[i] = null;
      continue;
    }
    const id = TOKEN_TO_ID.get(ch);
    if (id === undefined) {
      return createEmptyCells();
    }
    cells[i] = id;
  }
  return cells;
}

export function encodeColorGrid(cells: readonly (number | null)[]): string {
  let painted = false;
  let out = '';
  for (let i = 0; i < GRID_CELL_COUNT; i++) {
    const id = cells[i] ?? null;
    if (id === null) {
      out += WILDCARD_TOKEN;
      continue;
    }
    const swatch = SEMANTIC_PALETTE[id];
    if (!swatch) {
      out += WILDCARD_TOKEN;
      continue;
    }
    painted = true;
    out += swatch.token;
  }
  return painted ? out : '';
}

export function normalizeColorGrid(raw: string | null | undefined): string {
  return encodeColorGrid(decodeColorGrid(raw));
}

export function countPaintedCells(cells: readonly (number | null)[]): number {
  let count = 0;
  for (const cell of cells) {
    if (cell !== null) {
      count += 1;
    }
  }
  return count;
}

export function distinctPaintedSwatches(
  cells: readonly (number | null)[],
  limit = 3,
): SemanticColorSwatch[] {
  const counts = new Map<number, number>();
  for (const cell of cells) {
    if (cell !== null) {
      counts.set(cell, (counts.get(cell) ?? 0) + 1);
    }
  }
  return [...counts.entries()]
    .sort((a, b) => b[1] - a[1] || a[0] - b[0])
    .slice(0, limit)
    .map(([id]) => SEMANTIC_PALETTE[id])
    .filter((swatch): swatch is SemanticColorSwatch => swatch !== undefined);
}
