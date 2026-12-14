import type { ColorScheme } from '@lazytuihub/plugin-contract';
import { ActionButton, DialogTrigger, Popover, Text, ToggleButton } from '@react-spectrum/s2';
import Close from '@react-spectrum/s2/icons/Close';
import ColorHarmony from '@react-spectrum/s2/icons/ColorHarmony';
import Erase from '@react-spectrum/s2/icons/Erase';
import { type KeyboardEvent, type PointerEvent, useEffect, useMemo, useRef, useState } from 'react';
import { type GalleryMessageId, useGalleryI18n } from '../i18n';
import {
  countPaintedCells,
  decodeColorGrid,
  distinctPaintedSwatches,
  encodeColorGrid,
  GRID_CELL_COUNT,
  GRID_EDGE,
  SEMANTIC_PALETTE,
} from '../palette';
import type { GalleryAspectBucket } from '../types';

const GRID_CELLS = Array.from({ length: GRID_CELL_COUNT }, (_, index) => ({
  id: `r${Math.floor(index / GRID_EDGE)}c${index % GRID_EDGE}`,
  index,
  row: Math.floor(index / GRID_EDGE) + 1,
  col: (index % GRID_EDGE) + 1,
  isCenter: index === 12,
}));

const ASPECT_OPTIONS: ReadonlyArray<{
  readonly id: GalleryAspectBucket | null;
  readonly labelKey: GalleryMessageId;
}> = [
  { id: null, labelKey: 'gallery.aspect.all' },
  { id: 'landscape', labelKey: 'gallery.aspect.landscape' },
  { id: 'ultrawide', labelKey: 'gallery.aspect.ultrawide' },
  { id: 'portrait', labelKey: 'gallery.aspect.portrait' },
  { id: 'square', labelKey: 'gallery.aspect.square' },
];

type SketchTool = 'brush' | 'eraser';

interface ActiveStroke {
  readonly pointerId: number;
  readonly value: number | null;
}

interface ColorSketchPopoverProps {
  readonly colorGrid: string;
  readonly aspectFilter: GalleryAspectBucket | null;
  readonly colorScheme: ColorScheme;
  readonly onChangeGrid: (nextGrid: string) => void;
  readonly onClearGrid: () => void;
  readonly onChangeAspect: (nextAspect: GalleryAspectBucket | null) => void;
}

export function ColorSketchPopover({
  colorGrid,
  aspectFilter,
  colorScheme,
  onChangeGrid,
  onClearGrid,
  onChangeAspect,
}: ColorSketchPopoverProps) {
  const { t } = useGalleryI18n();
  const [selectedColor, setSelectedColor] = useState<number>(6);
  const [tool, setTool] = useState<SketchTool>('brush');
  const strokeRef = useRef<ActiveStroke | null>(null);
  const cellsRef = useRef<(number | null)[]>(decodeColorGrid(colorGrid));

  const cells = useMemo(() => decodeColorGrid(colorGrid), [colorGrid]);
  const paintedCount = useMemo(() => countPaintedCells(cells), [cells]);
  const previewSwatches = useMemo(() => distinctPaintedSwatches(cells, 3), [cells]);

  useEffect(() => {
    cellsRef.current = cells;
  }, [cells]);

  useEffect(() => {
    const endStroke = (event: globalThis.PointerEvent) => {
      if (strokeRef.current && strokeRef.current.pointerId === event.pointerId) {
        strokeRef.current = null;
      }
    };
    window.addEventListener('pointerup', endStroke);
    window.addEventListener('pointercancel', endStroke);
    return () => {
      window.removeEventListener('pointerup', endStroke);
      window.removeEventListener('pointercancel', endStroke);
    };
  }, []);

  const applyCellValue = (index: number, nextValue: number | null) => {
    const current = cellsRef.current;
    if (index < 0 || index >= GRID_CELL_COUNT || current[index] === nextValue) {
      return;
    }
    const next = [...current];
    next[index] = nextValue;
    cellsRef.current = next;
    onChangeGrid(encodeColorGrid(next));
  };

  const handleCellPointerDown = (index: number, event: PointerEvent<HTMLButtonElement>) => {
    if (event.button !== 0 && event.button !== 2) {
      return;
    }
    event.preventDefault();
    const isRightClick = event.button === 2;
    const isErase = isRightClick || tool === 'eraser';
    const currentVal = cellsRef.current[index] ?? null;
    const targetValue = isErase || currentVal === selectedColor ? null : selectedColor;
    strokeRef.current = { pointerId: event.pointerId, value: targetValue };
    applyCellValue(index, targetValue);
  };

  const handleGridPointerMove = (event: PointerEvent<HTMLFieldSetElement>) => {
    const active = strokeRef.current;
    if (!active || active.pointerId !== event.pointerId) {
      return;
    }
    const hit = document.elementFromPoint(event.clientX, event.clientY);
    const cellEl = hit?.closest<HTMLElement>('[data-sketch-cell]');
    if (!cellEl) {
      return;
    }
    const rawIdx = cellEl.dataset.sketchCell;
    if (rawIdx === undefined) {
      return;
    }
    const index = Number.parseInt(rawIdx, 10);
    if (!Number.isNaN(index)) {
      applyCellValue(index, active.value);
    }
  };

  const handleCellKeyDown = (index: number, event: KeyboardEvent<HTMLButtonElement>) => {
    if (event.key === 'Backspace' || event.key === 'Delete') {
      event.preventDefault();
      applyCellValue(index, null);
      return;
    }
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      const currentVal = cellsRef.current[index] ?? null;
      const targetValue = tool === 'eraser' || currentVal === selectedColor ? null : selectedColor;
      applyCellValue(index, targetValue);
    }
  };

  return (
    <div className="gal-sketch-control" data-active={paintedCount > 0}>
      <DialogTrigger>
        <ActionButton
          size="S"
          isQuiet={paintedCount > 0}
          UNSAFE_className={paintedCount > 0 ? 'gal-sketch-trigger-active' : undefined}
          aria-label={
            paintedCount > 0
              ? t('gallery.color.triggerActive', { count: paintedCount })
              : t('gallery.color.trigger')
          }
        >
          {paintedCount === 0 ? <ColorHarmony /> : null}
          <Text>
            {paintedCount > 0 ? (
              <span className="gal-sketch-pill-label">
                <span className="gal-sketch-dots" aria-hidden="true">
                  {previewSwatches.map((swatch) => (
                    <span
                      key={swatch.id}
                      className="gal-sketch-dot"
                      style={{ backgroundColor: swatch.hex }}
                    />
                  ))}
                </span>
                <span>{t('gallery.color.triggerActive', { count: paintedCount })}</span>
              </span>
            ) : (
              t('gallery.color.trigger')
            )}
          </Text>
        </ActionButton>
        <Popover
          placement="bottom start"
          padding="none"
          aria-label={t('gallery.color.popoverTitle')}
        >
          <div className="gal-sketch-popover" data-color-scheme={colorScheme}>
            <div className="gal-sketch-header">
              <div className="gal-sketch-title-group">
                <span className="gal-sketch-title">{t('gallery.color.popoverTitle')}</span>
                {paintedCount > 0 ? (
                  <span className="gal-sketch-count">
                    {t('gallery.color.paintedCount', { count: paintedCount })}
                  </span>
                ) : null}
              </div>
              <div className="gal-sketch-tools">
                <ToggleButton
                  size="S"
                  isSelected={tool === 'eraser'}
                  onChange={(selected) => setTool(selected ? 'eraser' : 'brush')}
                  aria-label={t('gallery.color.eraser')}
                >
                  <Erase />
                  <Text>{t('gallery.color.eraser')}</Text>
                </ToggleButton>
                <ActionButton
                  size="S"
                  isQuiet
                  isDisabled={paintedCount === 0}
                  onPress={onClearGrid}
                >
                  <Text>{t('gallery.color.clear')}</Text>
                </ActionButton>
              </div>
            </div>

            <div className="gal-sketch-stage">
              <fieldset
                className="gal-sketch-grid"
                data-aspect={aspectFilter ?? 'all'}
                aria-label={t('gallery.color.gridLabel')}
                onPointerMove={handleGridPointerMove}
                onContextMenu={(event) => event.preventDefault()}
              >
                {GRID_CELLS.map((cell) => {
                  const colorId = cells[cell.index] ?? null;
                  const swatch = colorId !== null ? SEMANTIC_PALETTE[colorId] : undefined;
                  const colorName = swatch ? t(swatch.labelKey) : t('gallery.color.any');
                  return (
                    <button
                      key={cell.id}
                      type="button"
                      className="gal-sketch-cell"
                      data-sketch-cell={cell.index}
                      data-filled={swatch ? 'true' : 'false'}
                      data-center={cell.isCenter ? 'true' : 'false'}
                      data-light={swatch?.isLight ? 'true' : 'false'}
                      style={swatch ? { backgroundColor: swatch.hex } : undefined}
                      aria-label={t('gallery.color.cellAria', {
                        row: cell.row,
                        col: cell.col,
                        color: colorName,
                      })}
                      onPointerDown={(event) => handleCellPointerDown(cell.index, event)}
                      onKeyDown={(event) => handleCellKeyDown(cell.index, event)}
                      onContextMenu={(event) => event.preventDefault()}
                    />
                  );
                })}
              </fieldset>
            </div>

            <div className="gal-sketch-aspect-row">
              <span className="gal-sketch-section-label">{t('gallery.section.aspect')}</span>
              <div className="gal-sketch-aspect-chips">
                {ASPECT_OPTIONS.map((option) => (
                  <button
                    key={option.id ?? 'all'}
                    type="button"
                    className="gal-sketch-aspect-chip"
                    data-active={aspectFilter === option.id}
                    onClick={() => onChangeAspect(option.id)}
                  >
                    {t(option.labelKey)}
                  </button>
                ))}
              </div>
            </div>

            <div className="gal-sketch-palette-section">
              <span className="gal-sketch-section-label">{t('gallery.color.paletteLabel')}</span>
              <div className="gal-sketch-palette">
                {SEMANTIC_PALETTE.map((swatch) => {
                  const isActive = tool === 'brush' && selectedColor === swatch.id;
                  const label = t(swatch.labelKey);
                  return (
                    <button
                      key={swatch.id}
                      type="button"
                      aria-pressed={isActive}
                      className="gal-sketch-swatch"
                      data-active={isActive}
                      data-light={swatch.isLight ? 'true' : 'false'}
                      style={{ backgroundColor: swatch.hex }}
                      title={label}
                      aria-label={label}
                      onClick={() => {
                        setSelectedColor(swatch.id);
                        setTool('brush');
                      }}
                    />
                  );
                })}
              </div>
            </div>

            <div className="gal-sketch-hint">{t('gallery.color.hint')}</div>
          </div>
        </Popover>
      </DialogTrigger>
      {paintedCount > 0 ? (
        <ActionButton
          size="S"
          isQuiet
          aria-label={t('gallery.color.clearAria')}
          onPress={onClearGrid}
          UNSAFE_className="gal-sketch-clear-btn"
        >
          <Close />
        </ActionButton>
      ) : null}
    </div>
  );
}
