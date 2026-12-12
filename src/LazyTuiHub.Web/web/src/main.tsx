import { Provider, ToastContainer } from '@react-spectrum/s2';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { StrictMode, useEffect } from 'react';
import { createRoot } from 'react-dom/client';
import { AppShell } from './components/AppShell';
import { useShellStore } from './state/shellStore';
import './styles.css';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
      staleTime: 10_000,
    },
  },
});

function HostRoot() {
  const colorScheme = useShellStore((state) => state.colorScheme);
  const reducedMotion = useShellStore((state) => state.reducedMotion);
  const locale =
    typeof navigator !== 'undefined' && navigator.language ? navigator.language : 'en-US';

  useEffect(() => {
    document.documentElement.dataset.colorScheme = colorScheme;
    document.documentElement.dataset.reducedMotion = reducedMotion ? 'true' : 'false';
    document.documentElement.style.colorScheme = colorScheme;
  }, [colorScheme, reducedMotion]);

  return (
    <Provider background="base" colorScheme={colorScheme} locale={locale}>
      <AppShell />
      <ToastContainer placement="bottom end" />
    </Provider>
  );
}

const container = document.getElementById('root');
if (container) {
  createRoot(container).render(
    <StrictMode>
      <QueryClientProvider client={queryClient}>
        <HostRoot />
      </QueryClientProvider>
    </StrictMode>,
  );
}
