import type { PluginMountContext, PluginMountHandle } from '@lazytuihub/plugin-contract';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { ReaderApp } from './components/ReaderApp';
import { createReaderStore, ReaderStoreContext } from './store';
import './styles.css';

export function mount(
  container: HTMLElement,
  initialContext: PluginMountContext,
): PluginMountHandle {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        retry: 1,
        staleTime: 30_000,
        refetchOnWindowFocus: false,
      },
      mutations: {
        retry: 0,
      },
    },
  });

  const store = createReaderStore(initialContext.storage);
  const root = createRoot(container);

  const render = (context: PluginMountContext) => {
    root.render(
      <StrictMode>
        <QueryClientProvider client={queryClient}>
          <ReaderStoreContext.Provider value={store}>
            <ReaderApp context={context} />
          </ReaderStoreContext.Provider>
        </QueryClientProvider>
      </StrictMode>,
    );
  };

  render(initialContext);

  return {
    update: render,
    unmount() {
      root.unmount();
      void queryClient.cancelQueries();
      queryClient.clear();
    },
  };
}
