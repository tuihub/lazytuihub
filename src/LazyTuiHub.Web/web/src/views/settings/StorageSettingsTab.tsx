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
import { formatErrorMessage } from '../../services/apiClient';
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

function formatTimestamp(iso: string | null): string {
  if (!iso) {
    return 'Never';
  }
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return iso;
  }
  return parsed.toLocaleString();
}

export function StorageSettingsTab() {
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
            ? 'Retention cleanup finished'
            : res.action === 'pause'
              ? 'Retention target paused'
              : 'Retention target resumed',
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: 'Retention action failed',
        description: formatErrorMessage(error, 'Request failed.'),
      });
    },
  });

  if (daoQuery.isLoading) {
    return (
      <div className={centerState}>
        <ProgressCircle aria-label="Loading storage and DAO state" isIndeterminate />
        <Text>Inspecting DAO providers and retention targets...</Text>
      </div>
    );
  }

  if (daoQuery.isError) {
    return (
      <InlineAlert variant="negative">
        <Heading>Unable to inspect Storage &amp; DAO</Heading>
        <Content>{formatErrorMessage(daoQuery.error, 'DAO inspection failed.')}</Content>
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
          <Heading>Shared retention scope</Heading>
          <Content>{data.cleanupNotice}</Content>
        </InlineAlert>
      ) : null}

      <section className={sectionCard} aria-label="Delegated retention targets">
        <div className={headerRow}>
          <div>
            <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
              Delegated Retention Targets
            </Heading>
            <Text styles={mutedText}>
              Pause, resume, or trigger immediate cleanup across explicitly delegated plugin tables.
            </Text>
          </div>
          <div className={inlineCluster}>
            <ActionButton onPress={() => void daoQuery.refetch()} isDisabled={daoQuery.isFetching}>
              <Refresh />
              <Text>Refresh</Text>
            </ActionButton>
            <Button
              variant="accent"
              isPending={retentionMutation.isPending}
              isDisabled={retentionMutation.isPending || data.retention.length === 0}
              onPress={() => retentionMutation.mutate({ action: 'clean' })}
            >
              Run Cleanup Now
            </Button>
          </div>
        </div>

        {data.retention.length === 0 ? (
          <Text styles={mutedText}>No delegated retention targets are currently registered.</Text>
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
                        {item.state}
                      </StatusLight>
                      <Badge variant="neutral" fillStyle="subtle" size="S">
                        {item.saved.owner}
                      </Badge>
                    </div>
                    <div className={mutedText}>
                      Last cleaned: {formatTimestamp(item.saved.lastCleanTime)} · Last deleted:{' '}
                      {item.saved.lastDeletedCount}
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
                      <Text>{item.saved.enabled ? 'Pause' : 'Resume'}</Text>
                    </ActionButton>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </section>

      <section className={sectionCard} aria-label="DAO providers">
        <div className={headerRow}>
          <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
            DAO Providers
          </Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {data.providers.length}
          </Badge>
        </div>

        {data.providers.length === 0 ? (
          <Text styles={mutedText}>No DAO providers published.</Text>
        ) : (
          <TableView aria-label="DAO providers" styles={style({ width: 'full' })}>
            <TableHeader>
              <Column id="provider" isRowHeader>
                Provider Plugin
              </Column>
              <Column id="mode">Mode</Column>
              <Column id="contract">Contract</Column>
              <Column id="instance">Instance</Column>
              <Column id="backend">Backend</Column>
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

      <section className={sectionCard} aria-label="Plugin DAO requirements and offers">
        <div className={headerRow}>
          <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
            Plugin DAO Requirements &amp; Offers
          </Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {data.requirements.length} plugin(s)
          </Badge>
        </div>

        <TableView aria-label="Plugin DAO requirements" styles={style({ width: 'full' })}>
          <TableHeader>
            <Column id="plugin" isRowHeader>
              Plugin
            </Column>
            <Column id="activation">Activation</Column>
            <Column id="requires">Requirements</Column>
            <Column id="offers">Offers</Column>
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
                    {item.activation}
                  </StatusLight>
                </Cell>
                <Cell>
                  {item.daoRequirements.length > 0
                    ? item.daoRequirements
                        .map((req) => `${req.key} (${req.mode}:${req.contract})`)
                        .join(', ')
                    : 'None'}
                </Cell>
                <Cell>
                  {item.daoOffers.length > 0
                    ? item.daoOffers
                        .map((offer) => `${offer.backend}/${offer.mode}:${offer.contract}`)
                        .join(', ')
                    : 'None'}
                </Cell>
              </Row>
            )}
          </TableBody>
        </TableView>
      </section>
    </div>
  );
}
