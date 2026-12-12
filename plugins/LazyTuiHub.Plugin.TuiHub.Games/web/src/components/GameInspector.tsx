import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  ActionButton,
  Badge,
  Button,
  Divider,
  Heading,
  InlineAlert,
  Link,
  ProgressCircle,
  StatusLight,
  Text,
} from '@react-spectrum/s2';
import CloseIcon from '@react-spectrum/s2/icons/Close';
import CloudIcon from '@react-spectrum/s2/icons/Cloud';
import DeviceDesktopIcon from '@react-spectrum/s2/icons/DeviceDesktop';
import EditIcon from '@react-spectrum/s2/icons/Edit';
import GlobeGridIcon from '@react-spectrum/s2/icons/GlobeGrid';
import LinkIcon from '@react-spectrum/s2/icons/Link';
import MagicWandIcon from '@react-spectrum/s2/icons/MagicWand';
import MoveIcon from '@react-spectrum/s2/icons/Move';
import OpenInIcon from '@react-spectrum/s2/icons/OpenIn';
import UndoIcon from '@react-spectrum/s2/icons/Undo';
import UnLinkIcon from '@react-spectrum/s2/icons/UnLink';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { GamesApi } from '../api';
import {
  DEFAULT_EDITABLE_FIELDS,
  formatAvailabilityStatus,
  formatDateTime,
  formatGameFieldLabel,
  formatPlaytime,
  formatProviderName,
  formatSessionDuration,
  getDetailPlaytimeSummary,
  getSafeExternalUrl,
  getUpstreamField,
} from '../format';
import { formatGamesError, useGamesI18n } from '../i18n';
import { useGamesStore } from '../store';
import type { GameAvailability, GameDetail, GamesLayoutMode, GamesOverview } from '../types';
import { CoverArt } from './CoverArt';

interface GameInspectorProps {
  readonly api: GamesApi;
  readonly context: PluginMountContext;
  readonly overview: GamesOverview | undefined;
  readonly isRssActive: boolean;
  readonly layoutMode: GamesLayoutMode;
  readonly isClosing?: boolean;
}

const actionBarStyle = style({
  display: 'flex',
  flexWrap: 'wrap',
  gap: 8,
  marginTop: 12,
});

const sectionDividerStyle = style({
  marginY: 16,
});

const centerStateStyle = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 28,
  textAlign: 'center',
  flexGrow: 1,
});

function collectAliases(detail: GameDetail): string[] {
  const seen = new Set<string>([detail.entry.title.toLowerCase()]);
  const aliases: string[] = [];
  const push = (value: string | null | undefined) => {
    if (!value) return;
    const trimmed = value.trim();
    if (!trimmed) return;
    const lower = trimmed.toLowerCase();
    if (seen.has(lower)) return;
    seen.add(lower);
    aliases.push(trimmed);
  };

  const otherTitleField = detail.fields.find((f) => f.field === 'Other title');
  if (otherTitleField) {
    for (const part of otherTitleField.value.split(',')) {
      push(part);
    }
  }
  for (const source of detail.sources) {
    push(source.title);
    push(source.alternativeTitle);
    for (const extra of source.otherTitles) {
      push(extra);
    }
  }
  return aliases;
}

export function GameInspector({
  api,
  context,
  overview,
  isRssActive,
  layoutMode,
  isClosing = false,
}: GameInspectorProps) {
  const { locale, t } = useGamesI18n();
  const queryClient = useQueryClient();
  const selectedGameId = useGamesStore((state) => state.selectedGameId);
  const setInspectorOpen = useGamesStore((state) => state.setInspectorOpen);
  const setCategory = useGamesStore((state) => state.setCategory);
  const openDialog = useGamesStore((state) => state.openDialog);

  const detailQuery = useQuery({
    queryKey: ['game', selectedGameId],
    queryFn: ({ signal }) => {
      if (!selectedGameId) {
        throw new Error('No game selected.');
      }
      return api.getGame(selectedGameId, signal);
    },
    enabled: Boolean(selectedGameId),
  });

  const invalidateAfterChange = async (gameId: string) => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['game', gameId] }),
      queryClient.invalidateQueries({ queryKey: ['shelf'] }),
      queryClient.invalidateQueries({ queryKey: ['overview'] }),
    ]);
  };

  const fillMutation = useMutation({
    mutationFn: (gameId: string) => api.fillMetadata(gameId),
    onSuccess: async (result, gameId) => {
      queryClient.setQueryData(['game', gameId], result.game);
      await invalidateAfterChange(gameId);
      context.notify({
        tone: result.linkedCount > 0 ? 'positive' : 'info',
        title:
          result.linkedCount > 0
            ? t('games.inspector.autoFillMatchedTitle', { count: result.linkedCount })
            : t('games.inspector.autoFillNoneTitle'),
        description:
          result.linkedCount > 0
            ? t('games.inspector.autoFillMatchedDesc')
            : t('games.inspector.autoFillNoneDesc'),
      });
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: t('games.inspector.autoFillFailedTitle'),
        description: formatGamesError(error, t, t('games.inspector.autoFillFailedFallback')),
      });
    },
  });

  const followNewsMutation = useMutation({
    mutationFn: (gameId: string) => api.followGameNews(gameId),
    onSuccess: (result) => {
      context.notify({
        tone: 'positive',
        title: t('games.inspector.followNewsSuccessTitle'),
        description: t('games.inspector.followNewsSuccessDesc', { count: result.feeds.length }),
      });
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: t('games.inspector.followNewsFailedTitle'),
        description: formatGamesError(error, t, t('games.inspector.followNewsFailedFallback')),
      });
    },
  });

  const restoreFieldMutation = useMutation({
    mutationFn: ({ gameId, field }: { gameId: string; field: string }) =>
      api.patchFields(gameId, { fields: { [field]: null } }),
    onSuccess: async (updated, { gameId, field }) => {
      queryClient.setQueryData(['game', gameId], updated);
      await invalidateAfterChange(gameId);
      context.notify({
        tone: 'info',
        title: t('games.inspector.restoredTitle', { field: formatGameFieldLabel(field, t) }),
        description: t('games.inspector.restoredDesc'),
      });
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: t('games.inspector.restoreFailedTitle'),
        description: formatGamesError(error, t, t('games.inspector.restoreFailedFallback')),
      });
    },
  });

  const unlinkMutation = useMutation({
    mutationFn: ({
      gameId,
      provider,
      sourceId,
    }: {
      gameId: string;
      provider: string;
      sourceId: string;
    }) => api.unlinkCatalog(gameId, provider, sourceId),
    onSuccess: async (updated, { gameId, provider, sourceId }) => {
      queryClient.setQueryData(['game', gameId], updated);
      await invalidateAfterChange(gameId);
      context.notify({
        tone: 'info',
        title: t('games.identify.toastUnlinkedTitle', {
          provider: formatProviderName(provider, t),
          sourceId,
        }),
      });
    },
    onError: (error) => {
      context.notify({
        tone: 'negative',
        title: t('games.inspector.unlinkFailedTitle'),
        description: formatGamesError(error, t, t('games.inspector.unlinkFailedFallback')),
      });
    },
  });

  const openReassign = (detail: GameDetail, observation: GameAvailability) => {
    openDialog({
      type: 'reassign-observation',
      gameId: detail.entry.id,
      gameTitle: detail.entry.title,
      observation,
    });
  };

  const isDrawer = layoutMode === 'medium';
  const isBottomSheet = layoutMode === 'mobile';
  const inspectorClass = `games-inspector${isDrawer ? ' is-drawer' : ''}${isBottomSheet ? ' is-bottom-sheet' : ''}${isClosing ? ' is-closing' : ''}`;

  return (
    <aside
      className={inspectorClass}
      inert={isClosing || undefined}
      aria-label={t('games.inspector.ariaLabel')}
    >
      {isBottomSheet ? <div className="games-sheet-handle" aria-hidden="true" /> : null}
      <div className="games-inspector-top">
        <span className="games-inspector-kicker">{t('games.inspector.kicker')}</span>
        <ActionButton
          size="XS"
          isQuiet
          aria-label={t('games.inspector.closeAria')}
          onPress={() => setInspectorOpen(false)}
        >
          <CloseIcon />
        </ActionButton>
      </div>

      {!selectedGameId ? (
        <div className={centerStateStyle}>
          <Text>{t('games.inspector.emptyPrompt')}</Text>
        </div>
      ) : detailQuery.isPending ? (
        <div className={centerStateStyle}>
          <ProgressCircle aria-label={t('games.inspector.loadingAria')} isIndeterminate />
          <Text>{t('games.inspector.loadingText')}</Text>
        </div>
      ) : detailQuery.isError ? (
        <div className="games-inspector-scroll">
          <InlineAlert variant="negative">
            <Heading>{t('games.inspector.loadErrorHeading')}</Heading>
            <Text>
              {formatGamesError(detailQuery.error, t, t('games.inspector.loadErrorFallback'))}
            </Text>
          </InlineAlert>
          <div className={actionBarStyle}>
            <Button variant="secondary" size="S" onPress={() => detailQuery.refetch()}>
              {t('games.common.retry')}
            </Button>
          </div>
        </div>
      ) : (
        <InspectorBody
          detail={detailQuery.data}
          overview={overview}
          locale={locale}
          isRssActive={isRssActive}
          isFilling={fillMutation.isPending}
          isFollowingNews={followNewsMutation.isPending}
          restoringField={
            restoreFieldMutation.isPending ? (restoreFieldMutation.variables?.field ?? null) : null
          }
          unlinkingKey={
            unlinkMutation.isPending && unlinkMutation.variables
              ? `${unlinkMutation.variables.provider}:${unlinkMutation.variables.sourceId}`
              : null
          }
          onCategoryClick={(cat) => setCategory(cat)}
          onEdit={() => openDialog({ type: 'edit-metadata', gameId: detailQuery.data.entry.id })}
          onIdentify={() =>
            openDialog({ type: 'identify-game', gameId: detailQuery.data.entry.id })
          }
          onAutoFill={() => fillMutation.mutate(detailQuery.data.entry.id)}
          onFollowNews={() => followNewsMutation.mutate(detailQuery.data.entry.id)}
          onRestoreField={(field) =>
            restoreFieldMutation.mutate({ gameId: detailQuery.data.entry.id, field })
          }
          onUnlinkSource={(provider, sourceId) =>
            unlinkMutation.mutate({ gameId: detailQuery.data.entry.id, provider, sourceId })
          }
          onReassign={(obs) => openReassign(detailQuery.data, obs)}
        />
      )}
    </aside>
  );
}

interface InspectorBodyProps {
  readonly detail: GameDetail;
  readonly overview: GamesOverview | undefined;
  readonly locale: string;
  readonly isRssActive: boolean;
  readonly isFilling: boolean;
  readonly isFollowingNews: boolean;
  readonly restoringField: string | null;
  readonly unlinkingKey: string | null;
  readonly onCategoryClick: (category: string) => void;
  readonly onEdit: () => void;
  readonly onIdentify: () => void;
  readonly onAutoFill: () => void;
  readonly onFollowNews: () => void;
  readonly onRestoreField: (field: string) => void;
  readonly onUnlinkSource: (provider: string, sourceId: string) => void;
  readonly onReassign: (obs: GameAvailability) => void;
}

function InspectorBody({
  detail,
  overview,
  locale,
  isRssActive,
  isFilling,
  isFollowingNews,
  restoringField,
  unlinkingKey,
  onCategoryClick,
  onEdit,
  onIdentify,
  onAutoFill,
  onFollowNews,
  onRestoreField,
  onUnlinkSource,
  onReassign,
}: InspectorBodyProps) {
  const { t } = useGamesI18n();
  const coverField = detail.fields.find((field) => field.field === 'Cover');
  const aliases = collectAliases(detail);
  const playtime = getDetailPlaytimeSummary(detail);
  const installations = detail.availability.filter((item) => item.location !== null);
  const onlineEntries = detail.availability.filter((item) => item.location === null);
  const needsMatch = detail.sources.length === 0;
  const canManageSources = overview?.permissions.canManageSources ?? false;

  const fieldOrder = overview?.editableFields ?? DEFAULT_EDITABLE_FIELDS;
  const fieldByName = new Map(detail.fields.map((field) => [field.field, field]));
  const orderedFieldNames = [
    ...fieldOrder,
    ...detail.fields.map((field) => field.field).filter((name) => !fieldOrder.includes(name)),
  ];

  return (
    <div className="games-inspector-scroll">
      <div className="games-inspector-header">
        <CoverArt
          src={coverField?.value}
          title={detail.entry.title}
          needsMatch={needsMatch}
          compact
          className="games-inspector-cover"
        />
        <div className="games-inspector-header-info">
          <h2 className="games-inspector-title">{detail.entry.title}</h2>
          {aliases.length > 0 ? (
            <p className="games-inspector-aliases" title={aliases.join(' · ')}>
              {aliases.join(' · ')}
            </p>
          ) : null}
          <div className="games-inspector-stats">
            <div className="games-stat-pill">
              <span className="games-stat-label">{t('games.inspector.playtime')}</span>
              <span className="games-stat-value games-tabular">
                {formatPlaytime(playtime.totalMinutes, t)}
              </span>
            </div>
            <div className="games-stat-pill">
              <span className="games-stat-label">{t('games.inspector.lastPlayed')}</span>
              <span className="games-stat-value games-tabular">
                {formatDateTime(playtime.lastPlayTime, locale)}
              </span>
            </div>
          </div>
        </div>
      </div>

      {detail.entry.categories.length > 0 ? (
        <section className="games-category-row" aria-label={t('games.inspector.categoriesAria')}>
          {detail.entry.categories.map((cat) => (
            <button
              key={cat}
              type="button"
              className="games-category-chip"
              title={t('games.inspector.filterByCategoryTitle', { category: cat })}
              onClick={() => onCategoryClick(cat)}
            >
              {cat}
            </button>
          ))}
        </section>
      ) : null}

      <div className={actionBarStyle}>
        <Button size="S" variant="secondary" isDisabled={!detail.canEdit} onPress={onEdit}>
          <EditIcon />
          <Text>{t('games.inspector.editButton')}</Text>
        </Button>
        <Button size="S" variant="secondary" isDisabled={!detail.canEdit} onPress={onIdentify}>
          <LinkIcon />
          <Text>{t('games.inspector.identifyButton')}</Text>
        </Button>
        <Button
          size="S"
          variant="secondary"
          isDisabled={!detail.canEdit || isFilling}
          onPress={onAutoFill}
        >
          <MagicWandIcon />
          <Text>
            {isFilling ? t('games.inspector.autoFilling') : t('games.inspector.autoFillButton')}
          </Text>
        </Button>
        {detail.hasNews && isRssActive ? (
          <Button size="S" variant="accent" isDisabled={isFollowingNews} onPress={onFollowNews}>
            <GlobeGridIcon />
            <Text>
              {isFollowingNews
                ? t('games.inspector.followingNews')
                : t('games.inspector.followNewsButton')}
            </Text>
          </Button>
        ) : null}
      </div>

      <Divider size="S" styles={sectionDividerStyle} />

      <section
        className="games-inspector-section"
        aria-label={t('games.inspector.localInstallationsAria')}
      >
        <div className="games-inspector-section-header">
          <span className="games-inspector-section-title">
            <DeviceDesktopIcon />
            <span>{t('games.inspector.localInstallationsTitle')}</span>
          </span>
          <Badge variant="neutral" fillStyle="subtle" size="S">
            {installations.length}
          </Badge>
        </div>

        {installations.length === 0 ? (
          <p className="games-inspector-empty">{t('games.inspector.localInstallationsEmpty')}</p>
        ) : (
          <div className="games-inspector-list">
            {installations.map((item) => {
              const key = `${item.origin}:${item.location ?? item.sourceId}`;
              const evidence = item.installation;
              return (
                <div key={key} className="games-obs-card">
                  <div className="games-obs-header">
                    <div className="games-obs-title-group">
                      <StatusLight variant="positive" size="S">
                        {item.label}
                      </StatusLight>
                      <Badge variant="neutral" fillStyle="subtle" size="S">
                        {formatProviderName(item.provider, t)}
                      </Badge>
                    </div>
                    {detail.canEdit && canManageSources ? (
                      <ActionButton size="XS" onPress={() => onReassign(item)}>
                        <MoveIcon />
                        <Text>{t('games.inspector.reassignButton')}</Text>
                      </ActionButton>
                    ) : null}
                  </div>
                  {item.location ? (
                    <div className="games-obs-path games-mono">{item.location}</div>
                  ) : null}
                  <div className="games-obs-meta">
                    <span>{formatAvailabilityStatus(item.status, t)}</span>
                    {evidence?.store ? (
                      <span>
                        {t('games.inspector.storePrefix', {
                          store: formatProviderName(evidence.store, t),
                        })}
                      </span>
                    ) : null}
                    {evidence?.engine ? (
                      <span>{t('games.inspector.enginePrefix', { engine: evidence.engine })}</span>
                    ) : null}
                    {evidence?.rule ? (
                      <span>{t('games.inspector.rulePrefix', { rule: evidence.rule })}</span>
                    ) : null}
                    {evidence?.titleFile ? (
                      <span>{t('games.inspector.filePrefix', { file: evidence.titleFile })}</span>
                    ) : null}
                  </div>
                  {evidence && evidence.signals.length > 0 ? (
                    <div className="games-chip-row">
                      {evidence.signals.map((signal) => (
                        <Badge key={signal} variant="neutral" fillStyle="outline" size="S">
                          {signal}
                        </Badge>
                      ))}
                    </div>
                  ) : null}
                </div>
              );
            })}
          </div>
        )}
      </section>

      <Divider size="S" styles={sectionDividerStyle} />

      <section
        className="games-inspector-section"
        aria-label={t('games.inspector.onlineInventoryAria')}
      >
        <div className="games-inspector-section-header">
          <span className="games-inspector-section-title">
            <CloudIcon />
            <span>{t('games.inspector.onlineInventoryTitle')}</span>
          </span>
          <Badge variant="neutral" fillStyle="subtle" size="S">
            {onlineEntries.length}
          </Badge>
        </div>

        {onlineEntries.length === 0 ? (
          <p className="games-inspector-empty">{t('games.inspector.onlineInventoryEmpty')}</p>
        ) : (
          <div className="games-inspector-list">
            {onlineEntries.map((item) => {
              const key = `${item.origin}:${item.sourceId}`;
              const platformEntries = item.activity?.platformMinutes
                ? Object.entries(item.activity.platformMinutes).filter(([, mins]) => mins > 0)
                : [];
              return (
                <div key={key} className="games-obs-card">
                  <div className="games-obs-header">
                    <div className="games-obs-title-group">
                      <Badge variant="informative" fillStyle="subtle" size="S">
                        {formatProviderName(item.provider, t)}
                      </Badge>
                      <span className="games-obs-label">{item.label}</span>
                    </div>
                    {detail.canEdit && canManageSources ? (
                      <ActionButton size="XS" onPress={() => onReassign(item)}>
                        <MoveIcon />
                        <Text>{t('games.inspector.reassignButton')}</Text>
                      </ActionButton>
                    ) : null}
                  </div>
                  <div className="games-obs-meta">
                    <span className="games-mono">
                      {t('games.inspector.idPrefix', { id: item.sourceId })}
                    </span>
                    <span>·</span>
                    <span>{formatAvailabilityStatus(item.status, t)}</span>
                  </div>
                  {item.activity ? (
                    <div className="games-obs-playtime">
                      <span className="games-tabular">
                        {t('games.inspector.totalPrefix', {
                          duration: formatPlaytime(item.activity.totalMinutes, t),
                        })}
                      </span>
                      {item.activity.recentMinutes ? (
                        <span className="games-tabular">
                          {t('games.inspector.recentPrefix', {
                            duration: formatPlaytime(item.activity.recentMinutes, t),
                          })}
                        </span>
                      ) : null}
                      {item.activity.lastPlayTime ? (
                        <span className="games-tabular">
                          {t('games.inspector.lastPrefix', {
                            date: formatDateTime(item.activity.lastPlayTime, locale),
                          })}
                        </span>
                      ) : null}
                      {platformEntries.map(([plat, mins]) => (
                        <Badge key={plat} variant="neutral" fillStyle="outline" size="S">
                          {plat}: {formatPlaytime(mins, t)}
                        </Badge>
                      ))}
                    </div>
                  ) : null}
                </div>
              );
            })}
          </div>
        )}
      </section>

      <Divider size="S" styles={sectionDividerStyle} />

      <section
        className="games-inspector-section"
        aria-label={t('games.inspector.linkedCatalogsAria')}
      >
        <div className="games-inspector-section-header">
          <span className="games-inspector-section-title">
            <LinkIcon />
            <span>{t('games.inspector.linkedCatalogsTitle')}</span>
          </span>
          <Badge variant={needsMatch ? 'notice' : 'neutral'} fillStyle="subtle" size="S">
            {needsMatch ? t('games.inspector.unmatchedBadge') : detail.sources.length}
          </Badge>
        </div>

        {detail.sources.length === 0 ? (
          <p className="games-inspector-empty">{t('games.inspector.linkedCatalogsEmpty')}</p>
        ) : (
          <div className="games-inspector-list">
            {detail.sources.map((source) => {
              const sourceKey = `${source.provider}:${source.externalId}`;
              const safeUrl = getSafeExternalUrl(source.uri);
              const isUnlinking = unlinkingKey === sourceKey;
              return (
                <div key={sourceKey} className="games-linked-source-row">
                  <div className="games-linked-source-info">
                    <Badge variant="neutral" fillStyle="subtle" size="S">
                      {formatProviderName(source.provider, t)}
                    </Badge>
                    <span className="games-mono games-linked-source-id">{source.externalId}</span>
                    {safeUrl ? (
                      <Link href={safeUrl} target="_blank" rel="noopener noreferrer" isQuiet>
                        <OpenInIcon />
                      </Link>
                    ) : null}
                  </div>
                  {detail.canEdit ? (
                    <ActionButton
                      size="XS"
                      isQuiet
                      isDisabled={isUnlinking}
                      aria-label={t('games.inspector.unlinkAria', { source: sourceKey })}
                      onPress={() => onUnlinkSource(source.provider, source.externalId)}
                    >
                      <UnLinkIcon />
                      <Text>
                        {isUnlinking
                          ? t('games.identify.unlinking')
                          : t('games.identify.unlinkButton')}
                      </Text>
                    </ActionButton>
                  ) : null}
                </div>
              );
            })}
          </div>
        )}
      </section>

      <Divider size="S" styles={sectionDividerStyle} />

      <section className="games-inspector-section" aria-label={t('games.inspector.provenanceAria')}>
        <div className="games-inspector-section-header">
          <span className="games-inspector-section-title">
            <span>{t('games.inspector.provenanceTitle')}</span>
          </span>
        </div>

        <dl className="games-provenance-list">
          {orderedFieldNames.map((fieldName) => {
            const fieldLabel = formatGameFieldLabel(fieldName, t);
            const effective = fieldByName.get(fieldName);
            const hasOverride = Object.hasOwn(detail.overrides, fieldName);
            const upstream = getUpstreamField(detail.sources, fieldName);
            const isRestoring = restoringField === fieldName;

            if (!effective && !hasOverride && !upstream) {
              return (
                <div key={fieldName} className="games-provenance-row">
                  <dt className="games-provenance-head">
                    <span className="games-provenance-name">{fieldLabel}</span>
                    <span className="games-provenance-source-muted">
                      {t('games.inspector.emptyField')}
                    </span>
                  </dt>
                </div>
              );
            }

            const effectiveValue = effective?.value ?? '';
            const safeCoverLink = fieldName === 'Cover' ? getSafeExternalUrl(effectiveValue) : null;

            return (
              <div key={fieldName} className="games-provenance-row">
                <dt className="games-provenance-head">
                  <span className="games-provenance-name">{fieldLabel}</span>
                  <div className="games-provenance-badges">
                    {hasOverride ? (
                      <Badge variant="notice" fillStyle="subtle" size="S">
                        {t('games.edit.fieldOverrideBadge')}
                      </Badge>
                    ) : effective ? (
                      <Badge variant="neutral" fillStyle="subtle" size="S">
                        {effective.source}
                      </Badge>
                    ) : null}
                    {hasOverride && detail.canEdit ? (
                      <ActionButton
                        size="XS"
                        isQuiet
                        isDisabled={isRestoring}
                        onPress={() => onRestoreField(fieldName)}
                      >
                        <UndoIcon />
                        <Text>
                          {isRestoring
                            ? t('games.inspector.restoring')
                            : t('games.inspector.restoreButton')}
                        </Text>
                      </ActionButton>
                    ) : null}
                  </div>
                </dt>
                <dd className="games-provenance-value">
                  {safeCoverLink ? (
                    <Link href={safeCoverLink} target="_blank" rel="noopener noreferrer">
                      {effectiveValue}
                    </Link>
                  ) : (
                    <span
                      className={
                        fieldName === 'Description'
                          ? 'games-provenance-description'
                          : 'games-provenance-text'
                      }
                    >
                      {effectiveValue}
                    </span>
                  )}
                  {hasOverride && upstream ? (
                    <span className="games-provenance-upstream">
                      {t('games.edit.upstreamValue', {
                        source: upstream.source,
                        value: upstream.value,
                      })}
                    </span>
                  ) : null}
                </dd>
              </div>
            );
          })}
        </dl>
      </section>

      {detail.sessions.length > 0 ? (
        <>
          <Divider size="S" styles={sectionDividerStyle} />
          <section
            className="games-inspector-section"
            aria-label={t('games.inspector.sessionsAria')}
          >
            <div className="games-inspector-section-header">
              <span className="games-inspector-section-title">
                <span>{t('games.inspector.sessionsTitle')}</span>
              </span>
              <Badge variant="neutral" fillStyle="subtle" size="S">
                {detail.sessions.length}
              </Badge>
            </div>
            <div className="games-inspector-list">
              {detail.sessions
                .slice(-5)
                .reverse()
                .map((session) => (
                  <div
                    key={`${session.device}-${session.startTime}-${session.duration}`}
                    className="games-session-row"
                  >
                    <span>{session.device}</span>
                    <span className="games-tabular">
                      {formatDateTime(session.startTime, locale)} ·{' '}
                      {formatSessionDuration(session.duration, t)}
                    </span>
                  </div>
                ))}
            </div>
          </section>
        </>
      ) : null}
    </div>
  );
}
