import type { PluginScopedStorage } from '@lazytuihub/plugin-contract';
import { createContext, useContext } from 'react';
import { createStore, type StoreApi, useStore } from 'zustand';
import type { AudioSortKey } from './types';

export interface AudioUiState {
  readonly sort: AudioSortKey;
  setSort(sort: AudioSortKey): void;
}

const SORT_KEY = 'audio.sort';

export function createAudioStore(storage: PluginScopedStorage): StoreApi<AudioUiState> {
  const savedSort = storage.get<AudioSortKey>(SORT_KEY);
  return createStore<AudioUiState>((set) => ({
    sort:
      savedSort === 'played' ||
      savedSort === 'title' ||
      savedSort === 'rating' ||
      savedSort === 'duration'
        ? savedSort
        : 'recent',
    setSort(sort) {
      storage.set(SORT_KEY, sort);
      set({ sort });
    },
  }));
}

export const AudioStoreContext = createContext<StoreApi<AudioUiState> | null>(null);

export function useAudioStore<T>(selector: (state: AudioUiState) => T): T {
  const store = useContext(AudioStoreContext);
  if (!store) {
    throw new Error('AudioStoreContext missing.');
  }
  return useStore(store, selector);
}
