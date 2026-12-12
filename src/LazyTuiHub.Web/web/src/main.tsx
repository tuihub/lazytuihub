import { Provider, ToastContainer } from '@react-spectrum/s2';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { StrictMode, useEffect } from 'react';
import { createRoot } from 'react-dom/client';
import { AppShell } from './components/AppShell';
import { HostIntlProvider } from './i18n';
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
  const locale = useShellStore((state) => state.locale);
  const refreshSystemLocale = useShellStore((state) => state.refreshSystemLocale);

  useEffect(() => {
    document.documentElement.dataset.colorScheme = colorScheme;
    document.documentElement.dataset.reducedMotion = reducedMotion ? 'true' : 'false';
    document.documentElement.style.colorScheme = colorScheme;
    document.documentElement.lang = locale;
  }, [colorScheme, reducedMotion, locale]);

  useEffect(() => {
    window.addEventListener('languagechange', refreshSystemLocale);
    return () => window.removeEventListener('languagechange', refreshSystemLocale);
  }, [refreshSystemLocale]);

  return (
    <Provider background="base" colorScheme={colorScheme} locale={locale}>
      <HostIntlProvider locale={locale}>
        <AppShell />
        <ToastContainer placement="bottom end" />
      </HostIntlProvider>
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
