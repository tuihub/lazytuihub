import type { ColorScheme, PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Button,
  DialogContainer,
  Heading,
  InlineAlert,
  ProgressCircle,
  Text,
  type TextFieldRef,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useContext, useDeferredValue, useEffect, useMemo, useRef } from 'react';
import { createGamesApi } from './api';
import { AddGameDialog } from './components/dialogs/AddGameDialog';
import { ConnectAccountDialog } from './components/dialogs/ConnectAccountDialog';
import { EditMetadataDialog } from './components/dialogs/EditMetadataDialog';
import { IdentifyGameDialog } from './components/dialogs/IdentifyGameDialog';
import { ReassignObservationDialog } from './components/dialogs/ReassignObservationDialog';
import { ScanDirectoryDialog } from './components/dialogs/ScanDirectoryDialog';
import { GameInspector } from './components/GameInspector';
import { GamesSidebar } from './components/GamesSidebar';
import { GamesTableView } from './components/GamesTableView';
import { PosterGrid } from './components/PosterGrid';
import { ShelfToolbar } from './components/ShelfToolbar';
import { SourcesView } from './components/SourcesView';
import { formatGamesError, useGamesI18n } from './i18n';
import { GamesStoreContext, useGamesStore } from './store';

interface GamesWorkspaceProps {
  readonly context: PluginMountContext;
  readonly colorScheme: ColorScheme;
}

const RSS_PLUGIN_ID = 'lazytuihub.plugin.tuihub.rss';

const loadingStateStyle = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 40,
  minHeight: 280,
});

const errorBoxStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  padding: 24,
  maxWidth: 520,
});

export function GamesWorkspace({ context, colorScheme }: GamesWorkspaceProps) {
  const { locale, t } = useGamesI18n();
  const queryClient = useQueryClient();
  const storeApi = useContext(GamesStoreContext);
  const searchRef = useRef<TextFieldRef<HTMLInputElement> | null>(null);

  const api = useMemo(() => createGamesApi(context.api), [context.api]);

  const section = useGamesStore((state) => state.section);
  const scope = useGamesStore((state) => state.scope);
  const connectionId = useGamesStore((state) => state.connectionId);
  const query = useGamesStore((state) => state.query);
  const category = useGamesStore((state) => state.category);
  const provider = useGamesStore((state) => state.provider);
  const sort = useGamesStore((state) => state.sort);
  const viewMode = useGamesStore((state) => state.viewMode);
  const inspectorOpen = useGamesStore((state) => state.inspectorOpen);
  const activeDialog = useGamesStore((state) => state.activeDialog);
  const closeDialog = useGamesStore((state) => state.closeDialog);

  const deferredQuery = useDeferredValue(query);

  const overviewQuery = useQuery({
    queryKey: ['overview'],
    queryFn: ({ signal }) => api.getOverview(signal),
  });

  const shelfParams = useMemo(
    () => ({
      query: deferredQuery,
      category,
      provider,
      scope,
      sort,
      connection: connectionId,
    }),
    [category, connectionId, deferredQuery, provider, scope, sort],
  );

  const shelfQuery = useQuery({
    queryKey: ['shelf', shelfParams],
    queryFn: ({ signal }) => api.getShelf(shelfParams, signal),
    enabled: section === 'library',
  });

  const isRssActive = context.activePluginIds.includes(RSS_PLUGIN_ID);

  useEffect(() => {
    if (!overviewQuery.data) return;
    const needsMatch = overviewQuery.data.scopeCounts.needsMatchCount;
    context.setPageBadge(needsMatch > 0 ? needsMatch : null);
  }, [context, overviewQuery.data]);

  useEffect(() => {
    return context.events.subscribeAll(() => {
      void queryClient.invalidateQueries({ queryKey: ['overview'] });
      void queryClient.invalidateQueries({ queryKey: ['shelf'] });
      void queryClient.invalidateQueries({ queryKey: ['game'] });
    });
  }, [context.events, queryClient]);

  useEffect(() => {
    if (!storeApi) return;
    const disposers = [
      context.shortcuts.register('Mod+1', (event) => {
        event.preventDefault();
        storeApi.getState().setViewMode('grid');
      }),
      context.shortcuts.register('Mod+2', (event) => {
        event.preventDefault();
        storeApi.getState().setViewMode('table');
      }),
      context.shortcuts.register('Mod+I', (event) => {
        event.preventDefault();
        storeApi.getState().toggleInspector();
      }),
      context.shortcuts.register('Mod+F', (event) => {
        event.preventDefault();
        const state = storeApi.getState();
        if (state.section !== 'library') {
          state.setSection('library');
        }
        window.requestAnimationFrame(() => {
          searchRef.current?.focus();
          searchRef.current?.select();
        });
      }),
      context.shortcuts.register('Escape', () => {
        const state = storeApi.getState();
        if (state.activeDialog) return;
        if (state.query.trim().length > 0) {
          state.setQuery('');
          return;
        }
        if (state.inspectorOpen) {
          state.setInspectorOpen(false);
        }
      }),
    ];
    return () => {
      for (const dispose of disposers) {
        dispose();
      }
    };
  }, [context.shortcuts, storeApi]);

  const handleRefresh = () => {
    void Promise.all([
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
      queryClient.invalidateQueries({ queryKey: ['game'] }),
    ]);
  };

  const overview = overviewQuery.data;
  const rawShelfItems = shelfQuery.data;
  const shelfItems = useMemo(() => {
    const list = rawShelfItems ?? [];
    if (sort !== 'Title' || list.length <= 1) {
      return list;
    }
    const collator = new Intl.Collator(locale, { numeric: true, sensitivity: 'base' });
    return [...list].sort((a, b) => collator.compare(a.title, b.title));
  }, [locale, rawShelfItems, sort]);
  const hasLibraryGames = (overview?.scopeCounts.allCount ?? 0) > 0;
  const hasActiveFilters = Boolean(
    query.trim() || category || provider || connectionId || scope !== 'All',
  );
  const isFiltered = hasActiveFilters || hasLibraryGames;
  const isRefreshing = overviewQuery.isFetching || shelfQuery.isFetching;

  return (
    <div
      className="games-workspace"
      data-color-scheme={colorScheme}
      data-reduced-motion={context.reducedMotion ? 'true' : 'false'}
    >
      <GamesSidebar overview={overview} />

      <main className="games-main" aria-label={t('games.workspace.mainAria')}>
        {section === 'sources' ? (
          overviewQuery.isPending ? (
            <div className={loadingStateStyle}>
              <ProgressCircle
                aria-label={t('games.workspace.loadingSourcesAria')}
                isIndeterminate
              />
              <Text>{t('games.workspace.loadingSourcesText')}</Text>
            </div>
          ) : overviewQuery.isError ? (
            <div className={errorBoxStyle}>
              <InlineAlert variant="negative">
                <Heading>{t('games.workspace.sourcesErrorHeading')}</Heading>
                <Text>{formatGamesError(overviewQuery.error, t)}</Text>
              </InlineAlert>
              <div>
                <Button variant="secondary" onPress={() => overviewQuery.refetch()}>
                  {t('games.common.retry')}
                </Button>
              </div>
            </div>
          ) : (
            <div className="games-main-scroll">
              <SourcesView
                api={api}
                context={context}
                overview={overviewQuery.data}
                isRssActive={isRssActive}
              />
            </div>
          )
        ) : (
          <>
            <ShelfToolbar
              overview={overview}
              resultCount={shelfItems.length}
              isRefreshing={isRefreshing}
              onRefresh={handleRefresh}
              searchRef={searchRef}
            />

            <div className="games-main-scroll">
              {overviewQuery.isError ? (
                <div className={errorBoxStyle}>
                  <InlineAlert variant="negative">
                    <Heading>{t('games.workspace.libraryErrorHeading')}</Heading>
                    <Text>{formatGamesError(overviewQuery.error, t)}</Text>
                  </InlineAlert>
                  <div>
                    <Button variant="secondary" onPress={handleRefresh}>
                      {t('games.common.retry')}
                    </Button>
                  </div>
                </div>
              ) : shelfQuery.isPending ? (
                <div className={loadingStateStyle}>
                  <ProgressCircle
                    aria-label={t('games.workspace.loadingGamesAria')}
                    isIndeterminate
                  />
                  <Text>{t('games.workspace.loadingGamesText')}</Text>
                </div>
              ) : shelfQuery.isError ? (
                <div className={errorBoxStyle}>
                  <InlineAlert variant="negative">
                    <Heading>{t('games.workspace.shelfErrorHeading')}</Heading>
                    <Text>{formatGamesError(shelfQuery.error, t)}</Text>
                  </InlineAlert>
                  <div>
                    <Button variant="secondary" onPress={() => shelfQuery.refetch()}>
                      {t('games.common.retry')}
                    </Button>
                  </div>
                </div>
              ) : viewMode === 'grid' ? (
                <PosterGrid items={shelfItems} overview={overview} isFiltered={isFiltered} />
              ) : (
                <GamesTableView
                  items={shelfItems}
                  overview={overview}
                  locale={locale}
                  isFiltered={isFiltered}
                />
              )}
            </div>
          </>
        )}
      </main>

      {section === 'library' && inspectorOpen ? (
        <GameInspector api={api} context={context} overview={overview} isRssActive={isRssActive} />
      ) : null}

      <DialogContainer onDismiss={closeDialog}>
        {activeDialog?.type === 'add-game' ? (
          <AddGameDialog api={api} context={context} overview={overview} onClose={closeDialog} />
        ) : activeDialog?.type === 'connect-account' ? (
          <ConnectAccountDialog
            api={api}
            context={context}
            overview={overview}
            defaultProvider={activeDialog.defaultProvider}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'scan-directory' ? (
          <ScanDirectoryDialog
            api={api}
            context={context}
            overview={overview}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'identify-game' ? (
          <IdentifyGameDialog
            api={api}
            context={context}
            overview={overview}
            gameId={activeDialog.gameId}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'edit-metadata' ? (
          <EditMetadataDialog
            api={api}
            context={context}
            overview={overview}
            gameId={activeDialog.gameId}
            onClose={closeDialog}
          />
        ) : activeDialog?.type === 'reassign-observation' ? (
          <ReassignObservationDialog
            api={api}
            context={context}
            gameId={activeDialog.gameId}
            gameTitle={activeDialog.gameTitle}
            observation={activeDialog.observation}
            onClose={closeDialog}
          />
        ) : null}
      </DialogContainer>
    </div>
  );
}
