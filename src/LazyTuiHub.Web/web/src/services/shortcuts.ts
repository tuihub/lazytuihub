import { useShellStore } from '../state/shellStore';

interface ParsedCombo {
  key: string;
  ctrl: boolean;
  meta: boolean;
  alt: boolean;
  shift: boolean;
  mod: boolean;
}

interface RegisteredShortcut {
  id: number;
  ownerId: string;
  combo: ParsedCombo;
  handler: (event: KeyboardEvent) => void;
}

function detectMacPlatform(): boolean {
  if (typeof navigator === 'undefined') {
    return false;
  }
  const platform =
    (navigator as Navigator & { userAgentData?: { platform?: string } }).userAgentData?.platform ??
    navigator.platform ??
    navigator.userAgent;
  return /mac|iphone|ipad|ipod/i.test(platform);
}

export const isMacPlatform = detectMacPlatform();

export function formatShortcutLabel(combo: string): string {
  const parts = combo.split('+').map((part) => part.trim());
  return parts
    .map((part) => {
      const lower = part.toLowerCase();
      if (lower === 'mod') {
        return isMacPlatform ? '⌘' : 'Ctrl';
      }
      if (lower === 'meta' || lower === 'cmd' || lower === 'command') {
        return isMacPlatform ? '⌘' : 'Win';
      }
      if (lower === 'ctrl' || lower === 'control') {
        return isMacPlatform ? '⌃' : 'Ctrl';
      }
      if (lower === 'alt' || lower === 'option') {
        return isMacPlatform ? '⌥' : 'Alt';
      }
      if (lower === 'shift') {
        return isMacPlatform ? '⇧' : 'Shift';
      }
      return part.length === 1 ? part.toUpperCase() : part;
    })
    .join(isMacPlatform ? '' : '+');
}

function normalizeKey(raw: string): string {
  const lower = raw.toLowerCase();
  if (lower === 'esc') {
    return 'escape';
  }
  if (lower === 'space' || lower === 'spacebar') {
    return ' ';
  }
  if (lower === 'plus') {
    return '+';
  }
  return lower;
}

function parseCombo(combo: string): ParsedCombo {
  const parts = combo
    .split('+')
    .map((part) => part.trim())
    .filter((part) => part.length > 0);

  let ctrl = false;
  let meta = false;
  let alt = false;
  let shift = false;
  let mod = false;
  let key = '';

  for (const part of parts) {
    const lower = part.toLowerCase();
    if (lower === 'mod') {
      mod = true;
    } else if (lower === 'ctrl' || lower === 'control') {
      ctrl = true;
    } else if (lower === 'meta' || lower === 'cmd' || lower === 'command') {
      meta = true;
    } else if (lower === 'alt' || lower === 'option') {
      alt = true;
    } else if (lower === 'shift') {
      shift = true;
    } else {
      key = normalizeKey(part);
    }
  }

  return { key, ctrl, meta, alt, shift, mod };
}

function matchesCombo(event: KeyboardEvent, combo: ParsedCombo): boolean {
  if (!combo.key) {
    return false;
  }
  if (normalizeKey(event.key) !== combo.key) {
    return false;
  }

  const expectedMeta = combo.meta || (combo.mod && isMacPlatform);
  const expectedCtrl = combo.ctrl || (combo.mod && !isMacPlatform);

  if (event.metaKey !== expectedMeta) {
    return false;
  }
  if (event.ctrlKey !== expectedCtrl) {
    return false;
  }
  if (event.altKey !== combo.alt) {
    return false;
  }
  // Ignore shift check for single punctuation symbols like '?' or '/' unless explicitly requested.
  const isPrintableSymbol = combo.key.length === 1 && !/[a-z0-9]/i.test(combo.key);
  if (!isPrintableSymbol && event.shiftKey !== combo.shift) {
    return false;
  }
  if (isPrintableSymbol && combo.shift && !event.shiftKey) {
    return false;
  }
  return true;
}

function isEditableTarget(target: EventTarget | null): boolean {
  if (!(target instanceof Element)) {
    return false;
  }
  if (
    target.closest(
      'input, textarea, select, [contenteditable=""], [contenteditable="true"], [contenteditable="plaintext-only"]',
    )
  ) {
    return true;
  }
  return target instanceof HTMLElement && target.isContentEditable;
}

class ShortcutDispatcher {
  private nextId = 1;
  private activeOwnerId: string | null = null;
  private readonly shortcuts = new Map<number, RegisteredShortcut>();
  private initialized = false;

  attach(): void {
    if (this.initialized || typeof window === 'undefined') {
      return;
    }
    this.initialized = true;
    window.addEventListener('keydown', this.handleKeyDown);
  }

  setActiveOwner(ownerId: string | null): void {
    this.activeOwnerId = ownerId;
  }

  register(ownerId: string, combo: string, handler: (event: KeyboardEvent) => void): () => void {
    this.attach();
    const id = this.nextId++;
    this.shortcuts.set(id, {
      id,
      ownerId,
      combo: parseCombo(combo),
      handler,
    });
    return () => {
      this.shortcuts.delete(id);
    };
  }

  clearOwner(ownerId: string): void {
    for (const [id, entry] of this.shortcuts) {
      if (entry.ownerId === ownerId) {
        this.shortcuts.delete(id);
      }
    }
    if (this.activeOwnerId === ownerId) {
      this.activeOwnerId = null;
    }
  }

  private readonly handleKeyDown = (event: KeyboardEvent): void => {
    if (event.isComposing || event.keyCode === 229) {
      return;
    }

    // Global Host shortcut: Cmd+K / Ctrl+K toggles Operations Palette
    if (
      (event.metaKey || event.ctrlKey) &&
      !event.altKey &&
      !event.shiftKey &&
      event.key.toLowerCase() === 'k'
    ) {
      const { directoryPrompt } = useShellStore.getState();
      if (!directoryPrompt) {
        event.preventDefault();
        useShellStore.getState().togglePalette();
        return;
      }
    }

    // Suppress plugin shortcuts while Host modal dialogs are open or focus is in editable elements.
    const { paletteOpen, directoryPrompt } = useShellStore.getState();
    if (paletteOpen || directoryPrompt) {
      return;
    }
    if (!this.activeOwnerId) {
      return;
    }
    if (isEditableTarget(event.target)) {
      return;
    }

    for (const entry of this.shortcuts.values()) {
      if (entry.ownerId !== this.activeOwnerId) {
        continue;
      }
      if (matchesCombo(event, entry.combo)) {
        entry.handler(event);
        if (event.defaultPrevented) {
          return;
        }
      }
    }
  };
}

export const shortcutDispatcher = new ShortcutDispatcher();
