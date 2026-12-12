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
import { useState } from 'react';
import { ApiError, hostFetchJson } from '../services/apiClient';
import type { NodesResponse, PeerNodeStatus } from '../types/api';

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
  return (
    <article className={surfaceCard}>
      <div className={cardHeader}>
        <div className={headerTitleGroup}>
          <DeviceDesktop />
          <div>
            <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
              {peer.id ?? 'Unidentified peer'}
            </Heading>
            <div className={monoText}>{peer.endpoint}</div>
          </div>
        </div>
        <StatusLight variant={peer.online ? 'positive' : 'negative'}>
          {peer.online ? 'Online' : 'Offline'}
        </StatusLight>
      </div>

      {peer.error ? (
        <InlineAlert variant="negative">
          <Heading>Unreachable diagnostic</Heading>
          <Content>{peer.error}</Content>
        </InlineAlert>
      ) : null}

      {peer.resources.length > 0 ? (
        <TagGroup
          label="Advertised resources"
          size="S"
          items={peer.resources.map((resource) => ({ id: resource, name: resource }))}
        >
          {(item) => <Tag id={item.id}>{item.name}</Tag>}
        </TagGroup>
      ) : (
        <span className={mutedText}>No advertised resources.</span>
      )}

      <Divider />

      <div className={opsGrid}>
        <OperationListBlock
          title="Exported operations"
          operations={peer.exportedOperations}
          emptyLabel="None exported"
        />
        <OperationListBlock
          title="Repeatable"
          operations={peer.repeatableOperations}
          emptyLabel="None"
        />
        <OperationListBlock title="Owned" operations={peer.ownedOperations} emptyLabel="None" />
      </div>
    </article>
  );
}

export function NodesView() {
  const [selectedEndpoint, setSelectedEndpoint] = useState<string | null>(null);

  const nodesQuery = useQuery({
    queryKey: ['host-nodes'],
    queryFn: () => hostFetchJson<NodesResponse>('/api/web/nodes'),
    refetchInterval: 30_000,
    retry: false,
  });

  const data = nodesQuery.data;
  const onlinePeers = data ? data.peers.filter((peer) => peer.online).length : 0;
  const offlinePeers = data ? data.peers.length - onlinePeers : 0;
  const selectedPeer =
    data?.peers.find((peer) => peer.endpoint === selectedEndpoint) ?? data?.peers[0] ?? null;

  return (
    <div className="lth-scroll-page">
      <div className={pageContainer}>
        <header className={headerRow}>
          <div className={headerTitleGroup}>
            <GlobeGrid />
            <div>
              <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
                Nodes &amp; Cluster
              </Heading>
              <Text styles={mutedText}>
                Inspect the primary coordinator, peer workers, advertised resources, and exported
                packet operations.
              </Text>
            </div>
          </div>

          <div className={headerMetaRow}>
            {data ? (
              <>
                <Badge variant="positive" fillStyle="subtle">
                  {onlinePeers + 1} online
                </Badge>
                {offlinePeers > 0 ? (
                  <Badge variant="negative" fillStyle="subtle">
                    {offlinePeers} offline
                  </Badge>
                ) : null}
              </>
            ) : null}
            <ActionButton
              onPress={() => void nodesQuery.refetch()}
              isDisabled={nodesQuery.isFetching}
            >
              <Refresh />
              <Text>{nodesQuery.isFetching ? 'Probing...' : 'Refresh'}</Text>
            </ActionButton>
          </div>
        </header>

        {nodesQuery.isLoading ? (
          <div className={centerState}>
            <ProgressCircle aria-label="Loading cluster topology" isIndeterminate />
            <Text>Probing cluster nodes...</Text>
          </div>
        ) : nodesQuery.isError ? (
          <InlineAlert variant="negative">
            <Heading>Unable to inspect cluster nodes</Heading>
            <Content>
              {nodesQuery.error instanceof ApiError
                ? nodesQuery.error.message
                : nodesQuery.error instanceof Error
                  ? nodesQuery.error.message
                  : 'Cluster topology probe failed.'}
            </Content>
          </InlineAlert>
        ) : data ? (
          <>
            <section className={surfaceCard} aria-label="Primary coordinator">
              <div className={cardHeader}>
                <div>
                  <div className={headerMetaRow}>
                    <Heading level={2} styles={style({ margin: 0, font: 'heading' })}>
                      Primary Coordinator
                    </Heading>
                    <Badge variant="informative" fillStyle="subtle">
                      Planner &amp; Scheduler
                    </Badge>
                  </div>
                  <div className={monoText}>Instance ID: {data.primary.id}</div>
                </div>
                <StatusLight variant="positive">Online</StatusLight>
              </div>

              {data.primary.resources.length > 0 ? (
                <TagGroup
                  label="Advertised resources"
                  size="S"
                  items={data.primary.resources.map((resource) => ({
                    id: resource,
                    name: resource,
                  }))}
                >
                  {(item) => <Tag id={item.id}>{item.name}</Tag>}
                </TagGroup>
              ) : (
                <Text styles={mutedText}>
                  No specialized resources advertised by the primary node.
                </Text>
              )}

              <Divider />

              <div className={opsGrid}>
                <OperationListBlock
                  title="Repeatable operations"
                  operations={data.primary.repeatableOperations}
                  emptyLabel="No repeatable operations registered"
                />
                <OperationListBlock
                  title="Owned operations"
                  operations={data.primary.ownedOperations}
                  emptyLabel="No owner-bound operations registered"
                />
                <OperationListBlock
                  title="Exported operations"
                  operations={data.primary.exportedOperations}
                  emptyLabel="No exported operations configured"
                />
              </div>
            </section>

            <section className={surfaceCard} aria-label="Peer worker nodes">
              <div className={cardHeader}>
                <div>
                  <Heading level={2} styles={style({ margin: 0, font: 'heading' })}>
                    Peer Worker Nodes
                  </Heading>
                  <Text styles={mutedText}>
                    Remote workers receive delegated workflow steps when local execution is
                    unavailable and fallback is permitted.
                  </Text>
                </div>
                <Badge variant="neutral" fillStyle="subtle">
                  {data.peers.length} configured
                </Badge>
              </div>

              {data.peers.length === 0 ? (
                <InlineAlert variant="informative">
                  <Heading>Single-node workspace</Heading>
                  <Content>
                    No peer workers are configured for this coordinator. All eligible workflow steps
                    execute locally on <strong>{data.primary.id}</strong>.
                  </Content>
                </InlineAlert>
              ) : (
                <>
                  <TableView
                    aria-label="Peer worker nodes"
                    selectionMode="single"
                    selectionStyle="highlight"
                    selectedKeys={selectedPeer ? new Set([selectedPeer.endpoint]) : new Set()}
                    onSelectionChange={(keys) => {
                      if (keys === 'all') {
                        return;
                      }
                      const first = keys.values().next().value;
                      if (typeof first === 'string') {
                        setSelectedEndpoint(first);
                      }
                    }}
                    styles={style({ width: 'full' })}
                  >
                    <TableHeader>
                      <Column id="id" isRowHeader>
                        Node ID
                      </Column>
                      <Column id="endpoint">Endpoint</Column>
                      <Column id="status">Status</Column>
                      <Column id="resources">Resources</Column>
                      <Column id="exported">Exported Ops</Column>
                      <Column id="diagnostic">Diagnostic</Column>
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
                              {peer.online ? 'Online' : 'Offline'}
                            </StatusLight>
                          </Cell>
                          <Cell>
                            {peer.resources.length > 0 ? peer.resources.join(', ') : 'None'}
                          </Cell>
                          <Cell>{peer.exportedOperations.length}</Cell>
                          <Cell>{peer.error ?? 'Healthy'}</Cell>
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
