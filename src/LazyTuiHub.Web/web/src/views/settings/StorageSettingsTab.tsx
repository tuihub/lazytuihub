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
    case 'enabled':
      return t('storage.retention.state.enabled');
    case 'active':
      return t('storage.retention.state.active');
    case 'paused':
      return t('storage.retention.state.paused');
    case 'blocked':
      return t('storage.retention.state.blocked');
    case 'error':
      return t('storage.retention.state.error');
    default:
      return state;
  }
}

function formatActivationState(activation: string, t: HostTranslateFn): string {
  switch (activation.toLowerCase()) {
    case 'active':
      return t('plugins.activation.active');
    case 'disabled':
      return t('plugins.activation.disabled');
    case 'blocked':
      return t('plugins.activation.blocked');
    case 'maintenance':
      return t('plugins.activation.maintenance');
    case 'inactive':
      return t('plugins.activation.inactive');
    case 'failed':
      return t('plugins.activation.failed');
    default:
      return activation;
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
      request: { action: 'clean' } | { action: 'pause' | 'resume'; owner: string; table: string },
    ) => {
      if (request.action === 'clean') {
        const retention = await cleanDaoRetention();
        return { action: request.action, retention };
      }
      if (request.action === 'pause') {
        const retention = await pauseDaoRetention(request.owner, request.table);
        return { action: request.action, retention };
      }
      const retention = await resumeDaoRetention(request.owner, request.table);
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
          <Content>{data.cleanupNotice}</Content>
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
              const targetKey = `${item.saved.owner}:${item.saved.table.tableNamespace}:${item.saved.table.table}`;
              return (
                <div key={targetKey} className="lth-retention-row">
                  <div className="lth-retention-info">
                    <div className={inlineCluster}>
                      <code className="lth-code-pill">
                        {item.saved.table.tableNamespace}.{item.saved.table.table}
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
                      <Badge variant="neutral" fillStyle="subtle" size="S">
                        {item.saved.owner}
                      </Badge>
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
                          table: item.saved.table.table,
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

      <section className={sectionCard} aria-label={t('storage.providers.sectionAria')}>
        <div className={headerRow}>
          <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
            {t('storage.providers.title')}
          </Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {data.providers.length}
          </Badge>
        </div>

        {data.providers.length === 0 ? (
          <Text styles={mutedText}>{t('storage.providers.empty')}</Text>
        ) : (
          <TableView
            aria-label={t('storage.providers.sectionAria')}
            styles={style({ width: 'full' })}
          >
            <TableHeader>
              <Column id="provider" isRowHeader>
                {t('storage.providers.colProvider')}
              </Column>
              <Column id="mode">{t('storage.providers.colMode')}</Column>
              <Column id="contract">{t('storage.providers.colContract')}</Column>
              <Column id="instance">{t('storage.providers.colInstance')}</Column>
              <Column id="backend">{t('storage.providers.colBackend')}</Column>
            </TableHeader>
            <TableBody
              items={data.providers.map((pub, idx) => ({
                ...pub,
                id: `${pub.provider}:${pub.capability.contract}:${pub.capability.instance}:${idx}`,
              }))}
            >
              {(pub) => (
                <Row id={pub.id} textValue={pub.provider}>
                  <Cell>
                    <span className={monoText}>{pub.provider}</span>
                  </Cell>
                  <Cell>{pub.capability.mode}</Cell>
                  <Cell>
                    <span className={monoText}>{pub.capability.contract}</span>
                  </Cell>
                  <Cell>{pub.capability.instance}</Cell>
                  <Cell>{pub.capability.backend}</Cell>
                </Row>
              )}
            </TableBody>
          </TableView>
        )}
      </section>

      <section className={sectionCard} aria-label={t('storage.requirements.sectionAria')}>
        <div className={headerRow}>
          <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
            {t('storage.requirements.title')}
          </Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {t('storage.requirements.count', { count: data.requirements.length })}
          </Badge>
        </div>

        <TableView
          aria-label={t('storage.requirements.tableAria')}
          styles={style({ width: 'full' })}
        >
          <TableHeader>
            <Column id="plugin" isRowHeader>
              {t('storage.requirements.colPlugin')}
            </Column>
            <Column id="activation">{t('storage.requirements.colActivation')}</Column>
            <Column id="requires">{t('storage.requirements.colRequirements')}</Column>
            <Column id="offers">{t('storage.requirements.colOffers')}</Column>
          </TableHeader>
          <TableBody items={data.requirements}>
            {(item) => (
              <Row id={item.plugin} textValue={item.plugin}>
                <Cell>
                  <span className={monoText}>{item.plugin}</span>
                </Cell>
                <Cell>
                  <StatusLight
                    size="S"
                    variant={item.activation.toLowerCase() === 'active' ? 'positive' : 'neutral'}
                  >
                    {formatActivationState(item.activation, t)}
                  </StatusLight>
                </Cell>
                <Cell>
                  {item.daoRequirements.length > 0
                    ? item.daoRequirements
                        .map((req) => `${req.key} (${req.mode}:${req.contract})`)
                        .join(', ')
                    : t('common.none')}
                </Cell>
                <Cell>
                  {item.daoOffers.length > 0
                    ? item.daoOffers
                        .map((offer) => `${offer.backend}/${offer.mode}:${offer.contract}`)
                        .join(', ')
                    : t('common.none')}
                </Cell>
              </Row>
            )}
          </TableBody>
        </TableView>
      </section>
    </div>
  );
}
