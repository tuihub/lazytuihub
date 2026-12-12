import type { PluginMountContext, PluginMountHandle } from '@lazytuihub/plugin-contract';
import { Provider } from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { StrictMode, useSyncExternalStore } from 'react';
import { createRoot } from 'react-dom/client';
import { GamesWorkspace } from './GamesWorkspace';
import { GamesIntlProvider, resolveGamesLocale } from './i18n';
import { createGamesStore, GamesStoreContext } from './store';
import './styles.css';

const providerStyle = style({
  height: 'full',
  width: 'full',
  minHeight: 0,
  display: 'flex',
  flexDirection: 'column',
});

function GamesRoot({ context }: { readonly context: PluginMountContext }) {
  const colorScheme = useSyncExternalStore(
    context.theme.subscribe,
    context.theme.get,
    context.theme.get,
  );
  const rawLocale = useSyncExternalStore(
    context.locale.subscribe,
    context.locale.get,
    context.locale.get,
  );
  const resolvedLocale = resolveGamesLocale(rawLocale);

  return (
    <Provider
      colorScheme={colorScheme}
      locale={resolvedLocale}
      elementType="div"
      background="base"
      styles={providerStyle}
    >
      <GamesIntlProvider locale={resolvedLocale}>
        <GamesWorkspace context={context} colorScheme={colorScheme} />
      </GamesIntlProvider>
    </Provider>
  );
}

export function mount(
  container: HTMLElement,
  initialContext: PluginMountContext,
): PluginMountHandle {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        retry: 1,
        refetchOnWindowFocus: false,
      },
    },
  });
  const store = createGamesStore(initialContext.storage);
  const root = createRoot(container);

  const render = (context: PluginMountContext) => {
    root.render(
      <StrictMode>
        <QueryClientProvider client={queryClient}>
          <GamesStoreContext.Provider value={store}>
            <GamesRoot context={context} />
          </GamesStoreContext.Provider>
        </QueryClientProvider>
      </StrictMode>,
    );
  };

  render(initialContext);

  return {
    update: render,
    unmount() {
      root.unmount();
      queryClient.clear();
    },
  };
}
