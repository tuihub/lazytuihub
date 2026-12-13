import {
  ActionButton,
  Badge,
  Button,
  Cell,
  Column,
  Content,
  Heading,
  InlineAlert,
  ProgressCircle,
  Row,
  StatusLight,
  TableBody,
  TableHeader,
  TableView,
  Text,
} from '@react-spectrum/s2';
import Pause from '@react-spectrum/s2/icons/Pause';
import Play from '@react-spectrum/s2/icons/Play';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { type HostTranslateFn, useHostI18n } from '../../i18n';
import { formatHostError } from '../../services/apiClient';
import {
  cleanDaoRetention,
  inspectDao,
  pauseDaoRetention,
  resumeDaoRetention,
} from '../../services/controlApi';
import { notifyHost } from '../../state/shellStore';

const stack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 20,
});

const sectionCard = style({
  backgroundColor: 'base',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'xl',
  padding: 20,
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const headerRow = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 12,
  flexWrap: 'wrap',
});

const inlineCluster = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const monoText = style({
  font: 'code-xs',
  color: 'body',
});

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 36,
});

function formatTimestamp(iso: string | null, locale: string, neverLabel: string): string {
  if (!iso) {
    return neverLabel;
  }
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return iso;
  }
  return new Intl.DateTimeFormat(locale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(parsed);
}

function formatRetentionState(state: string, t: HostTranslateFn): string {
  switch (state.toLowerCase()) {
    case 'ready':
      return t('storage.retention.state.ready');
    case 'paused':
      return t('storage.retention.state.paused');
    case 'failed':
      return t('storage.retention.state.failed');
    default:
      return state;
  }
}

export function StorageSettingsTab() {
  const { locale, t } = useHostI18n();
  const queryClient = useQueryClient();

  const daoQuery = useQuery({
    queryKey: ['host-dao'],
    queryFn: inspectDao,
    retry: false,
  });

  const retentionMutation = useMutation({
    mutationFn: async (
      request:
        | { action: 'clean' }
        | { action: 'pause' | 'resume'; owner: string; collection: string },
    ) => {
      if (request.action === 'clean') {
        const retention = await cleanDaoRetention();
        return { action: request.action, retention };
      }
      if (request.action === 'pause') {
        const retention = await pauseDaoRetention(request.owner, request.collection);
        return { action: request.action, retention };
      }
      const retention = await resumeDaoRetention(request.owner, request.collection);
      return { action: request.action, retention };
    },
    onSuccess: (res) => {
      void queryClient.invalidateQueries({ queryKey: ['host-dao'] });
      notifyHost({
        tone: 'positive',
        title:
          res.action === 'clean'
            ? t('storage.retention.toastCleaned')
            : res.action === 'pause'
              ? t('storage.retention.toastPaused')
              : t('storage.retention.toastResumed'),
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: t('storage.retention.toastFailed'),
        description: formatHostError(error, t, t('common.requestFailed'), locale),
      });
    },
  });

  if (daoQuery.isLoading) {
    return (
      <div className={centerState}>
        <ProgressCircle aria-label={t('storage.loadingAria')} isIndeterminate />
        <Text>{t('storage.loadingText')}</Text>
      </div>
    );
  }

  if (daoQuery.isError) {
    return (
      <InlineAlert variant="negative">
        <Heading>{t('storage.loadFailedHeading')}</Heading>
        <Content>
          {formatHostError(daoQuery.error, t, t('storage.loadFailedFallback'), locale)}
        </Content>
      </InlineAlert>
    );
  }

  const data = daoQuery.data;
  if (!data) {
    return null;
  }

  return (
    <div className={stack}>
      {data.cleanupNotice ? (
        <InlineAlert variant="informative">
          <Heading>{t('storage.cleanupScopeHeading')}</Heading>
          <Content>{t('storage.cleanupScopeBody')}</Content>
        </InlineAlert>
      ) : null}

      <section className={sectionCard} aria-label={t('storage.retention.sectionAria')}>
        <div className={headerRow}>
          <div>
            <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
              {t('storage.retention.title')}
            </Heading>
            <Text styles={mutedText}>{t('storage.retention.desc')}</Text>
          </div>
          <div className={inlineCluster}>
            <ActionButton onPress={() => void daoQuery.refetch()} isDisabled={daoQuery.isFetching}>
              <Refresh />
              <Text>{t('common.refresh')}</Text>
            </ActionButton>
            <Button
              variant="accent"
              isPending={retentionMutation.isPending}
              isDisabled={retentionMutation.isPending || data.retention.length === 0}
              onPress={() => retentionMutation.mutate({ action: 'clean' })}
            >
              {t('storage.retention.runCleanup')}
            </Button>
          </div>
        </div>

        {data.retention.length === 0 ? (
          <Text styles={mutedText}>{t('storage.retention.empty')}</Text>
        ) : (
          <div className={stack}>
            {data.retention.map((item) => {
              const targetKey = `${item.saved.owner}:${item.saved.collection}`;
              return (
                <div key={targetKey} className="lth-retention-row">
                  <div className="lth-retention-info">
                    <div className={inlineCluster}>
                      <code className="lth-code-pill">
                        {item.saved.owner}.{item.saved.collection}
                      </code>
                      <StatusLight
                        size="S"
                        variant={
                          item.saved.lastError
                            ? 'negative'
                            : item.saved.enabled
                              ? 'positive'
                              : 'neutral'
                        }
                      >
                        {formatRetentionState(item.state, t)}
                      </StatusLight>
                    </div>
                    <div className={mutedText}>
                      {t('storage.retention.meta', {
                        lastClean: formatTimestamp(
                          item.saved.lastCleanTime,
                          locale,
                          t('common.never'),
                        ),
                        count: item.saved.lastDeletedCount,
                      })}
                      {item.reason ? ` · ${item.reason}` : ''}
                    </div>
                    {item.saved.lastError ? (
                      <div className="lth-error-inline">{item.saved.lastError}</div>
                    ) : null}
                  </div>
                  <div>
                    <ActionButton
                      size="S"
                      isDisabled={retentionMutation.isPending}
                      onPress={() =>
                        retentionMutation.mutate({
                          action: item.saved.enabled ? 'pause' : 'resume',
                          owner: item.saved.owner,
                          collection: item.saved.collection,
                        })
                      }
                    >
                      {item.saved.enabled ? <Pause /> : <Play />}
                      <Text>
                        {item.saved.enabled
                          ? t('storage.retention.pause')
                          : t('storage.retention.resume')}
                      </Text>
                    </ActionButton>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </section>

      <section className={sectionCard} aria-label={t('storage.migrations.sectionAria')}>
        <div className={headerRow}>
          <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
            {t('storage.migrations.title')}
          </Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {t('storage.migrations.count', { count: data.migrations.length })}
          </Badge>
        </div>

        {data.migrations.length === 0 ? (
          <Text styles={mutedText}>{t('storage.migrations.empty')}</Text>
        ) : (
          <TableView
            aria-label={t('storage.migrations.tableAria')}
            styles={style({ width: 'full' })}
          >
            <TableHeader>
              <Column id="owner" isRowHeader>
                {t('storage.migrations.colOwner')}
              </Column>
              <Column id="count">{t('storage.migrations.colAppliedCount')}</Column>
              <Column id="latest">{t('storage.migrations.colLatest')}</Column>
              <Column id="appliedAt">{t('storage.migrations.colLastApplied')}</Column>
            </TableHeader>
            <TableBody items={data.migrations}>
              {(track) => (
                <Row id={track.ownerId} textValue={track.ownerId}>
                  <Cell>
                    <span className={monoText}>{track.ownerId}</span>
                  </Cell>
                  <Cell>{track.appliedCount}</Cell>
                  <Cell>
                    <span className={monoText}>{track.latestMigrationId || t('common.none')}</span>
                  </Cell>
                  <Cell>{formatTimestamp(track.lastApplyTime, locale, t('common.never'))}</Cell>
                </Row>
              )}
            </TableBody>
          </TableView>
        )}
      </section>
    </div>
  );
}
