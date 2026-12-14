import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { createStore, type StoreApi, useStore } from 'zustand';
import type { GallerySortKey, GalleryViewMode } from './types';

export interface GalleryUiState {
  readonly viewMode: GalleryViewMode;
  readonly sort: GallerySortKey;
  setViewMode(mode: GalleryViewMode): void;
  setSort(sort: GallerySortKey): void;
}

const VIEW_STORAGE_KEY = 'gallery.viewMode';
const SORT_STORAGE_KEY = 'gallery.sort';

export function createGalleryStore(storage: PluginScopedStorage): StoreApi<GalleryUiState> {
  const savedView = storage.get<GalleryViewMode>(VIEW_STORAGE_KEY);
  const savedSort = storage.get<GallerySortKey>(SORT_STORAGE_KEY);
  return createStore<GalleryUiState>((set) => ({
    viewMode: savedView === 'grid' || savedView === 'table' ? savedView : 'waterfall',
    sort:
      savedSort === 'captured' ||
      savedSort === 'title' ||
      savedSort === 'rating' ||
      savedSort === 'size'
        ? savedSort
        : 'recent',
    setViewMode(mode) {
      storage.set(VIEW_STORAGE_KEY, mode);
      set({ viewMode: mode });
    },
    setSort(sort) {
      storage.set(SORT_STORAGE_KEY, sort);
      set({ sort });
    },
  }));
}

export const GalleryStoreContext = createContext<StoreApi<GalleryUiState> | null>(null);

export function useGalleryStore<T>(selector: (state: GalleryUiState) => T): T {
  const store = useContext(GalleryStoreContext);
  if (!store) {
    throw new Error('GalleryStoreContext missing.');
  }
  return useStore(store, selector);
}
