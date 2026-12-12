import {
  ActionButton,
  Badge,
  Cell,
  Column,
  Content,
  Divider,
  Heading,
  InlineAlert,
  ProgressCircle,
  Row,
  StatusLight,
  TableBody,
  TableHeader,
  TableView,
  Tag,
  TagGroup,
  Text,
} from '@react-spectrum/s2';
import DeviceDesktop from '@react-spectrum/s2/icons/DeviceDesktop';
import GlobeGrid from '@react-spectrum/s2/icons/GlobeGrid';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQuery } from '@tanstack/react-query';
import { HostMessage, useHostI18n } from '../i18n';
import { formatHostError } from '../services/apiClient';
import { inspectCluster } from '../services/controlApi';
import type { PeerNodeStatus } from '../types/api';

const pageContainer = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 20,
  padding: 24,
  maxWidth: '[1280px]',
  width: 'full',
  marginX: 'auto',
  boxSizing: 'border-box',
});

const headerRow = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 16,
  flexWrap: 'wrap',
});

const headerTitleGroup = style({
  display: 'flex',
  alignItems: 'center',
  gap: 12,
});

const headerMetaRow = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const surfaceCard = style({
  backgroundColor: 'base',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'xl',
  padding: 20,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
  boxSizing: 'border-box',
});

const cardHeader = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 12,
  flexWrap: 'wrap',
});

const opsGrid = style({
  display: 'grid',
  gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))',
  gap: 16,
});

const opsColumn = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 8,
  padding: 12,
  backgroundColor: 'layer-1',
  borderRadius: 'lg',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
});

const monoText = style({
  font: 'code-xs',
  color: 'body',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const chipList = style({
  display: 'flex',
  flexWrap: 'wrap',
  gap: 8,
});

const peerCardsGrid = style({
  display: 'grid',
  gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))',
  gap: 16,
});

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 48,
});

function OperationListBlock({
  title,
  operations,
  emptyLabel,
}: {
  title: string;
  operations: readonly string[];
  emptyLabel: string;
}) {
  return (
    <div className={opsColumn}>
      <div className={cardHeader}>
        <Heading level={4} styles={style({ margin: 0, font: 'heading-2xs' })}>
          {title}
        </Heading>
        <Badge variant="neutral" fillStyle="subtle">
          {operations.length}
        </Badge>
      </div>
      {operations.length > 0 ? (
        <div className={chipList}>
          {operations.map((op) => (
            <code key={op} className="lth-code-pill">
              {op}
            </code>
          ))}
        </div>
      ) : (
        <span className={mutedText}>{emptyLabel}</span>
      )}
    </div>
  );
}

function PeerDetailCard({ peer }: { peer: PeerNodeStatus }) {
  const { t } = useHostI18n();
  return (
    <article className={surfaceCard}>
      <div className={cardHeader}>
        <div className={headerTitleGroup}>
          <DeviceDesktop />
          <div>
            <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
              {peer.id ?? t('nodes.peers.unidentified')}
            </Heading>
            <div className={monoText}>{peer.endpoint}</div>
          </div>
        </div>
        <StatusLight variant={peer.online ? 'positive' : 'negative'}>
          {peer.online ? t('common.online') : t('common.offline')}
        </StatusLight>
      </div>

      {peer.error ? (
        <InlineAlert variant="negative">
          <Heading>{t('nodes.peers.unreachableHeading')}</Heading>
          <Content>{peer.error}</Content>
        </InlineAlert>
      ) : null}

      {peer.resources.length > 0 ? (
        <TagGroup
          label={t('nodes.resourcesLabel')}
          size="S"
          items={peer.resources.map((resource) => ({ id: resource, name: resource }))}
        >
          {(item) => <Tag id={item.id}>{item.name}</Tag>}
        </TagGroup>
      ) : (
        <span className={mutedText}>{t('nodes.peers.noResources')}</span>
      )}

      <Divider />

      <div className={opsGrid}>
        <OperationListBlock
          title={t('nodes.ops.exported')}
          operations={peer.exportedOperations}
          emptyLabel={t('nodes.ops.noneExported')}
        />
        <OperationListBlock
          title={t('nodes.ops.repeatableShort')}
          operations={peer.repeatableOperations}
          emptyLabel={t('common.none')}
        />
        <OperationListBlock
          title={t('nodes.ops.ownedShort')}
          operations={peer.ownedOperations}
          emptyLabel={t('common.none')}
        />
      </div>
    </article>
  );
}

export function NodesView() {
  const { locale, t } = useHostI18n();
  const nodesQuery = useQuery({
    queryKey: ['host-nodes'],
    queryFn: inspectCluster,
    refetchInterval: 30_000,
    retry: false,
  });

  const data = nodesQuery.data;
  const onlinePeers = data ? data.peers.filter((peer) => peer.online).length : 0;
  const offlinePeers = data ? data.peers.length - onlinePeers : 0;

  return (
    <div className="lth-scroll-page">
      <div className={pageContainer}>
        <header className={headerRow}>
          <div className={headerTitleGroup}>
            <GlobeGrid />
            <div>
              <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
                {t('nodes.title')}
              </Heading>
              <Text styles={mutedText}>{t('nodes.subtitle')}</Text>
            </div>
          </div>

          <div className={headerMetaRow}>
            {data ? (
              <>
                <Badge variant="positive" fillStyle="subtle">
                  {t('nodes.onlineCount', { count: onlinePeers + 1 })}
                </Badge>
                {offlinePeers > 0 ? (
                  <Badge variant="negative" fillStyle="subtle">
                    {t('nodes.offlineCount', { count: offlinePeers })}
                  </Badge>
                ) : null}
              </>
            ) : null}
            <ActionButton
              onPress={() => void nodesQuery.refetch()}
              isDisabled={nodesQuery.isFetching}
            >
              <Refresh />
              <Text>{nodesQuery.isFetching ? t('nodes.probing') : t('common.refresh')}</Text>
            </ActionButton>
          </div>
        </header>

        {nodesQuery.isLoading ? (
          <div className={centerState}>
            <ProgressCircle aria-label={t('nodes.loadingAria')} isIndeterminate />
            <Text>{t('nodes.loadingText')}</Text>
          </div>
        ) : nodesQuery.isError ? (
          <InlineAlert variant="negative">
            <Heading>{t('nodes.loadFailedHeading')}</Heading>
            <Content>
              {formatHostError(nodesQuery.error, t, t('nodes.loadFailedFallback'), locale)}
            </Content>
          </InlineAlert>
        ) : data ? (
          <>
            <section className={surfaceCard} aria-label={t('nodes.primary.sectionAria')}>
              <div className={cardHeader}>
                <div>
                  <div className={headerMetaRow}>
                    <Heading level={2} styles={style({ margin: 0, font: 'heading' })}>
                      {t('nodes.primary.title')}
                    </Heading>
                    <Badge variant="informative" fillStyle="subtle">
                      {t('nodes.primary.roleBadge')}
                    </Badge>
                  </div>
                  <div className={monoText}>
                    {t('nodes.primary.instanceId', { id: data.primary.id })}
                  </div>
                </div>
                <StatusLight variant="positive">{t('common.online')}</StatusLight>
              </div>

              {data.primary.resources.length > 0 ? (
                <TagGroup
                  label={t('nodes.resourcesLabel')}
                  size="S"
                  items={data.primary.resources.map((resource) => ({
                    id: resource,
                    name: resource,
                  }))}
                >
                  {(item) => <Tag id={item.id}>{item.name}</Tag>}
                </TagGroup>
              ) : (
                <Text styles={mutedText}>{t('nodes.primary.noResources')}</Text>
              )}

              <Divider />

              <div className={opsGrid}>
                <OperationListBlock
                  title={t('nodes.ops.repeatable')}
                  operations={data.primary.repeatableOperations}
                  emptyLabel={t('nodes.ops.repeatableEmpty')}
                />
                <OperationListBlock
                  title={t('nodes.ops.owned')}
                  operations={data.primary.ownedOperations}
                  emptyLabel={t('nodes.ops.ownedEmpty')}
                />
                <OperationListBlock
                  title={t('nodes.ops.exported')}
                  operations={data.primary.exportedOperations}
                  emptyLabel={t('nodes.ops.exportedEmpty')}
                />
              </div>
            </section>

            <section className={surfaceCard} aria-label={t('nodes.peers.sectionAria')}>
              <div className={cardHeader}>
                <div>
                  <Heading level={2} styles={style({ margin: 0, font: 'heading' })}>
                    {t('nodes.peers.title')}
                  </Heading>
                  <Text styles={mutedText}>{t('nodes.peers.desc')}</Text>
                </div>
                <Badge variant="neutral" fillStyle="subtle">
                  {t('nodes.peers.configuredCount', { count: data.peers.length })}
                </Badge>
              </div>

              {data.peers.length === 0 ? (
                <InlineAlert variant="informative">
                  <Heading>{t('nodes.peers.singleNodeHeading')}</Heading>
                  <Content>
                    <HostMessage
                      id="nodes.peers.singleNodeBody"
                      values={{
                        id: data.primary.id,
                        strong: (chunks) => <strong>{chunks}</strong>,
                      }}
                    />
                  </Content>
                </InlineAlert>
              ) : (
                <>
                  <TableView
                    aria-label={t('nodes.peers.sectionAria')}
                    styles={style({ width: 'full' })}
                  >
                    <TableHeader>
                      <Column id="id" isRowHeader>
                        {t('nodes.peers.colNodeId')}
                      </Column>
                      <Column id="endpoint">{t('nodes.peers.colEndpoint')}</Column>
                      <Column id="status">{t('nodes.peers.colStatus')}</Column>
                      <Column id="resources">{t('nodes.peers.colResources')}</Column>
                      <Column id="exported">{t('nodes.peers.colExported')}</Column>
                      <Column id="diagnostic">{t('nodes.peers.colDiagnostic')}</Column>
                    </TableHeader>
                    <TableBody items={data.peers}>
                      {(peer) => (
                        <Row id={peer.endpoint} textValue={peer.id ?? peer.endpoint}>
                          <Cell>
                            <span className={monoText}>{peer.id ?? '—'}</span>
                          </Cell>
                          <Cell>
                            <span className={monoText}>{peer.endpoint}</span>
                          </Cell>
                          <Cell>
                            <StatusLight variant={peer.online ? 'positive' : 'negative'}>
                              {peer.online ? t('common.online') : t('common.offline')}
                            </StatusLight>
                          </Cell>
                          <Cell>
                            {peer.resources.length > 0
                              ? peer.resources.join(', ')
                              : t('common.none')}
                          </Cell>
                          <Cell>{peer.exportedOperations.length}</Cell>
                          <Cell>{peer.error ?? t('nodes.peers.healthy')}</Cell>
                        </Row>
                      )}
                    </TableBody>
                  </TableView>

                  <div className={peerCardsGrid}>
                    {data.peers.map((peer) => (
                      <PeerDetailCard key={peer.endpoint} peer={peer} />
                    ))}
                  </div>
                </>
              )}
            </section>
          </>
        ) : null}
      </div>
    </div>
  );
}
