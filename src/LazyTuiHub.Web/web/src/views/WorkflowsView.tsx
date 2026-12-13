import {
  ActionButton,
  Badge,
  Button,
  Content,
  Divider,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  ProgressCircle,
  StatusLight,
  Text,
} from '@react-spectrum/s2';
import Layers from '@react-spectrum/s2/icons/Layers';
import Layout from '@react-spectrum/s2/icons/Layout';
import Play from '@react-spectrum/s2/icons/Play';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery } from '@tanstack/react-query';
import {
  Background,
  BackgroundVariant,
  Controls,
  type Edge,
  MarkerType,
  MiniMap,
  type NodeChangeset,
  type NodeTypes,
  ReactFlow,
  ReactFlowProvider,
} from '@xyflow/react';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useHostI18n } from '../i18n';
import { formatHostError } from '../services/apiClient';
import { executeWorkflow, inspectWorkflowCatalog } from '../services/controlApi';
import { notifyHost, useShellStore } from '../state/shellStore';
import type {
  WorkflowConnection,
  WorkflowExecuteResponse,
  WorkflowNode,
  WorkflowNodeDescriptor,
  WorkflowOverview,
  WorkflowPortDescriptor,
} from '../types/api';
import { type WorkflowCanvasNode, WorkflowNodeCard } from './WorkflowNodeCard';

interface WorkflowsViewProps {
  clusterId: string;
}

type StoredPositions = Record<string, { x: number; y: number }>;

const nodeTypes: NodeTypes = {
  workflowNode: WorkflowNodeCard,
};

const outerLayout = style({
  display: 'flex',
  flexDirection: 'column',
  height: 'full',
  minHeight: 0,
  width: 'full',
  overflow: 'hidden',
});

const toolbarBar = style({
  display: 'flex',
  alignItems: 'end',
  justifyContent: 'space-between',
  gap: 12,
  paddingX: 20,
  paddingY: 12,
  borderBottomWidth: 1,
  borderBottomStyle: 'solid',
  borderColor: 'gray-200',
  backgroundColor: 'base',
  flexWrap: 'wrap',
  flexShrink: 0,
});

const toolbarGroup = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
  flexWrap: 'wrap',
});

const toolbarMeta = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
  paddingBottom: 4,
});

const bannerStack = style({
  paddingX: 20,
  paddingTop: 12,
  display: 'flex',
  flexDirection: 'column',
  gap: 8,
  flexShrink: 0,
});

const workspaceSplit = style({
  display: 'flex',
  flexGrow: 1,
  minHeight: 0,
  overflow: 'hidden',
});

const canvasStage = style({
  flexGrow: 1,
  minWidth: 0,
  minHeight: 0,
  position: 'relative',
  backgroundColor: 'layer-1',
});

const outputDrawer = style({
  borderTopWidth: 1,
  borderTopStyle: 'solid',
  borderColor: 'gray-200',
  backgroundColor: 'base',
  maxHeight: '[260px]',
  overflowY: 'auto',
  paddingX: 20,
  paddingY: 12,
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  flexShrink: 0,
});

const outputHeader = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 12,
});

const outputGrid = style({
  display: 'grid',
  gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))',
  gap: 12,
});

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  height: 'full',
  padding: 32,
});

const errorAlertWrap = style({
  maxWidth: '[540px]',
  width: 'full',
});

function layoutStorageKey(clusterId: string, workflowName: string): string {
  return `lth:host:wf-layout:${clusterId}:${workflowName}`;
}

function readStoredPositions(clusterId: string, workflowName: string): StoredPositions {
  try {
    const raw = window.localStorage.getItem(layoutStorageKey(clusterId, workflowName));
    if (!raw) {
      return {};
    }
    return JSON.parse(raw) as StoredPositions;
  } catch {
    return {};
  }
}

function writeStoredPositions(
  clusterId: string,
  workflowName: string,
  nodes: readonly WorkflowCanvasNode[],
): void {
  const positions: StoredPositions = {};
  for (const node of nodes) {
    positions[node.id] = {
      x: Math.round(node.position.x),
      y: Math.round(node.position.y),
    };
  }
  try {
    window.localStorage.setItem(
      layoutStorageKey(clusterId, workflowName),
      JSON.stringify(positions),
    );
  } catch {
    // Ignore storage quota errors.
  }
}

function computeAutoLayout(
  nodes: readonly WorkflowNode[],
  connections: readonly WorkflowConnection[],
): StoredPositions {
  const incoming = new Map<string, Set<string>>();
  const outgoing = new Map<string, Set<string>>();
  for (const node of nodes) {
    incoming.set(node.id, new Set());
    outgoing.set(node.id, new Set());
  }
  for (const edge of connections) {
    if (incoming.has(edge.target) && outgoing.has(edge.source) && edge.source !== edge.target) {
      incoming.get(edge.target)?.add(edge.source);
      outgoing.get(edge.source)?.add(edge.target);
    }
  }

  const level = new Map<string, number>();
  const queue: string[] = [];
  for (const node of nodes) {
    if ((incoming.get(node.id)?.size ?? 0) === 0) {
      level.set(node.id, 0);
      queue.push(node.id);
    }
  }

  let cursor = 0;
  while (cursor < queue.length) {
    const id = queue[cursor++];
    const currentLevel = level.get(id) ?? 0;
    for (const nextId of outgoing.get(id) ?? []) {
      const candidate = currentLevel + 1;
      if (candidate <= nodes.length && candidate > (level.get(nextId) ?? -1)) {
        level.set(nextId, candidate);
        queue.push(nextId);
      }
    }
  }

  for (const node of nodes) {
    if (!level.has(node.id)) {
      level.set(node.id, 0);
    }
  }

  const columns = new Map<number, WorkflowNode[]>();
  for (const node of nodes) {
    const col = level.get(node.id) ?? 0;
    const list = columns.get(col) ?? [];
    list.push(node);
    columns.set(col, list);
  }

  const positions: StoredPositions = {};
  const colSpacing = 360;
  const rowSpacing = 220;
  const sortedCols = Array.from(columns.keys()).sort((a, b) => a - b);

  for (const col of sortedCols) {
    const group = columns.get(col) ?? [];
    group.forEach((node, rowIndex) => {
      positions[node.id] = {
        x: 48 + col * colSpacing,
        y: 48 + rowIndex * rowSpacing,
      };
    });
  }

  return positions;
}

function buildFallbackPorts(
  nodeId: string,
  connections: readonly WorkflowConnection[],
): { inputs: WorkflowPortDescriptor[]; outputs: WorkflowPortDescriptor[] } {
  const inNames = new Set<string>();
  const outNames = new Set<string>();
  for (const edge of connections) {
    if (edge.target === nodeId) {
      inNames.add(edge.targetPort);
    }
    if (edge.source === nodeId) {
      outNames.add(edge.sourcePort);
    }
  }
  return {
    inputs: Array.from(inNames).map((port) => ({ port, dataType: 'unknown', delivery: 'Stream' })),
    outputs: Array.from(outNames).map((port) => ({
      port,
      dataType: 'unknown',
      delivery: 'Stream',
    })),
  };
}

function makeEdgeId(
  source: string,
  sourcePort: string,
  target: string,
  targetPort: string,
): string {
  return `${source}:${sourcePort}->${target}:${targetPort}`;
}

function buildCanvasEdges(connections: readonly WorkflowConnection[]): Edge[] {
  return connections.map((edge) => ({
    id: makeEdgeId(edge.source, edge.sourcePort, edge.target, edge.targetPort),
    source: edge.source,
    sourceHandle: edge.sourcePort,
    target: edge.target,
    targetHandle: edge.targetPort,
    type: 'smoothstep',
    animated: false,
    markerEnd: { type: MarkerType.ArrowClosed },
  }));
}

function formatSettingsJson(settingsJson: string | undefined): string {
  const raw = settingsJson?.trim();
  if (!raw) {
    return '{}';
  }
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

function WorkflowsCanvasInner({ clusterId }: WorkflowsViewProps) {
  const { locale, t } = useHostI18n();
  const colorScheme = useShellStore((state) => state.colorScheme);

  const workflowsQuery = useQuery({
    queryKey: ['host-workflows'],
    queryFn: inspectWorkflowCatalog,
    retry: false,
  });

  const [selectedName, setSelectedName] = useState<string | null>(null);
  const [nodes, setNodes] = useState<WorkflowCanvasNode[]>([]);
  const [edges, setEdges] = useState<Edge[]>([]);
  const [executionResult, setExecutionResult] = useState<WorkflowExecuteResponse | null>(null);
  const [executionError, setExecutionError] = useState<string | null>(null);
  const [drawerOpen, setDrawerOpen] = useState(false);

  const descriptorsByType = useMemo(() => {
    const map = new Map<string, WorkflowNodeDescriptor>();
    for (const descriptor of workflowsQuery.data?.nodes ?? []) {
      map.set(descriptor.type, descriptor);
    }
    return map;
  }, [workflowsQuery.data?.nodes]);

  const workflows = workflowsQuery.data?.workflows ?? [];
  const activeWorkflow: WorkflowOverview | null = useMemo(() => {
    if (workflows.length === 0) {
      return null;
    }
    if (selectedName) {
      const exact = workflows.find((wf) => wf.workflow === selectedName);
      if (exact) {
        return exact;
      }
    }
    return workflows[0];
  }, [workflows, selectedName]);

  useEffect(() => {
    if (!selectedName && workflows.length > 0) {
      setSelectedName(workflows[0].workflow);
    }
  }, [selectedName, workflows]);

  const lastLoadedRef = useRef<{ name: string; signature: string } | null>(null);

  const hydrateFromWorkflow = useCallback(
    (workflow: WorkflowOverview) => {
      const def = workflow.definition;
      const savedPositions = readStoredPositions(clusterId, workflow.workflow);
      const autoPositions = computeAutoLayout(def.nodes, def.connections);
      const plannedById = new Map(
        (workflow.plan?.nodes ?? []).map((plannedNode) => [plannedNode.id, plannedNode]),
      );

      const canvasNodes: WorkflowCanvasNode[] = def.nodes.map((pipelineNode) => {
        const descriptor = descriptorsByType.get(pipelineNode.type) ?? null;
        const fallbackPorts = buildFallbackPorts(pipelineNode.id, def.connections);
        const nodeProblems = workflow.problems.filter(
          (problem) => problem.nodeId === pipelineNode.id,
        );
        const boundaryInputs = def.inputs
          .filter((port) => port.node === pipelineNode.id)
          .map((port) => port.port);
        const boundaryOutputs = def.outputs
          .filter((port) => port.node === pipelineNode.id)
          .map((port) => port.port);
        const position = savedPositions[pipelineNode.id] ??
          autoPositions[pipelineNode.id] ?? {
            x: 64,
            y: 64,
          };
        return {
          id: pipelineNode.id,
          type: 'workflowNode',
          position,
          data: {
            nodeId: pipelineNode.id,
            nodeType: pipelineNode.type,
            pluginId: pipelineNode.pluginId ?? descriptor?.ownerPlugin ?? null,
            requiredResources: [...pipelineNode.requiredResources],
            settingsText: formatSettingsJson(pipelineNode.settingsJson),
            descriptor,
            planned: plannedById.get(pipelineNode.id) ?? null,
            problems: nodeProblems,
            boundaryInputs,
            boundaryOutputs,
            fallbackInputs: fallbackPorts.inputs,
            fallbackOutputs: fallbackPorts.outputs,
          },
        };
      });

      setNodes(canvasNodes);
      setEdges(buildCanvasEdges(def.connections));
    },
    [clusterId, descriptorsByType],
  );

  useEffect(() => {
    if (!activeWorkflow) {
      setNodes([]);
      setEdges([]);
      lastLoadedRef.current = null;
      return;
    }
    const signature = JSON.stringify({
      workflow: activeWorkflow.workflow,
      definition: activeWorkflow.definition,
      problems: activeWorkflow.problems,
      plan: activeWorkflow.plan,
    });
    if (
      lastLoadedRef.current?.name !== activeWorkflow.workflow ||
      lastLoadedRef.current.signature !== signature
    ) {
      lastLoadedRef.current = { name: activeWorkflow.workflow, signature };
      hydrateFromWorkflow(activeWorkflow);
    }
  }, [activeWorkflow, hydrateFromWorkflow]);

  const handleSelectWorkflow = (name: string) => {
    setSelectedName(name);
    setExecutionResult(null);
    setExecutionError(null);
    lastLoadedRef.current = null;
    const found = workflows.find((wf) => wf.workflow === name);
    if (found) {
      hydrateFromWorkflow(found);
    }
  };

  const handleNodesChange = useCallback(
    (changes: NodeChangeset<WorkflowCanvasNode>) => {
      const positionChanges = changes.getByType('position');
      setNodes((prev) => {
        const updated = changes.applyTo(prev);
        if (activeWorkflow && positionChanges.some((change) => !change.dragging)) {
          writeStoredPositions(clusterId, activeWorkflow.workflow, updated);
        }
        return updated;
      });
    },
    [activeWorkflow, clusterId],
  );

  const handleAutoLayout = () => {
    if (!activeWorkflow) {
      return;
    }
    const positions = computeAutoLayout(
      activeWorkflow.definition.nodes,
      activeWorkflow.definition.connections,
    );
    setNodes((prev) => {
      const next = prev.map((node) => ({
        ...node,
        position: positions[node.id] ?? node.position,
      }));
      writeStoredPositions(clusterId, activeWorkflow.workflow, next);
      return next;
    });
  };

  const executeMutation = useMutation({
    mutationFn: (workflowName: string) => executeWorkflow(workflowName),
    onSuccess: (result) => {
      setExecutionResult(result);
      setExecutionError(null);
      setDrawerOpen(true);
      notifyHost({
        tone: 'positive',
        title: t('workflows.toast.executedTitle'),
        description: t('workflows.toast.executedDesc', {
          workflow: result.workflow,
          count: result.outputs.length,
        }),
      });
    },
    onError: (error) => {
      const message = formatHostError(error, t, t('workflows.toast.executeFailedFallback'), locale);
      setExecutionError(message);
      setDrawerOpen(true);
      notifyHost({
        tone: 'negative',
        title: t('workflows.toast.executeFailedTitle'),
        description: message,
      });
    },
  });

  const unavailablePeers = activeWorkflow?.plan?.unavailablePeers ?? {};
  const unavailablePeerEntries = Object.entries(unavailablePeers);
  const workflowProblems = activeWorkflow?.problems ?? [];

  if (workflowsQuery.isLoading) {
    return (
      <div className={centerState}>
        <ProgressCircle aria-label={t('workflows.loadingAria')} isIndeterminate />
        <Text>{t('workflows.loadingText')}</Text>
      </div>
    );
  }

  if (workflowsQuery.isError) {
    return (
      <div className={centerState}>
        <div className={errorAlertWrap}>
          <InlineAlert variant="negative">
            <Heading>{t('workflows.loadFailedHeading')}</Heading>
            <Content>
              {formatHostError(workflowsQuery.error, t, t('workflows.loadFailedFallback'), locale)}
            </Content>
          </InlineAlert>
        </div>
      </div>
    );
  }

  return (
    <div className={outerLayout}>
      <header className={toolbarBar}>
        <div className={toolbarGroup}>
          <Picker
            label={t('workflows.pickerLabel')}
            placeholder={t('workflows.pickerPlaceholder')}
            selectedKey={activeWorkflow?.workflow ?? null}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                handleSelectWorkflow(key);
              }
            }}
            styles={style({ minWidth: '[240px]' })}
          >
            {workflows.map((wf) => (
              <PickerItem key={wf.workflow} id={wf.workflow} textValue={wf.workflow}>
                {wf.problems.length > 0
                  ? t('workflows.pickerIssueSuffix', {
                      name: wf.workflow,
                      count: wf.problems.length,
                    })
                  : wf.workflow}
              </PickerItem>
            ))}
          </Picker>

          {activeWorkflow ? (
            <div className={toolbarMeta}>
              <StatusLight variant={activeWorkflow.executable ? 'positive' : 'negative'}>
                {activeWorkflow.executable
                  ? t('workflows.status.executable')
                  : t('workflows.status.blocked')}
              </StatusLight>
              <Badge variant="neutral" fillStyle="subtle">
                {t('workflows.readOnlyBadge')}
              </Badge>
              <Badge variant="neutral" fillStyle="subtle">
                {t('workflows.bufferBadge', {
                  capacity:
                    activeWorkflow.definition.bufferCapacity > 0
                      ? activeWorkflow.definition.bufferCapacity
                      : 16,
                })}
              </Badge>
              {activeWorkflow.definition.inputs.length > 0 ? (
                <Badge variant="informative" fillStyle="subtle">
                  {t('workflows.boundaryInCount', {
                    count: activeWorkflow.definition.inputs.length,
                  })}
                </Badge>
              ) : null}
              {activeWorkflow.definition.outputs.length > 0 ? (
                <Badge variant="informative" fillStyle="subtle">
                  {t('workflows.boundaryOutCount', {
                    count: activeWorkflow.definition.outputs.length,
                  })}
                </Badge>
              ) : null}
            </div>
          ) : null}
        </div>

        <div className={toolbarGroup}>
          <ActionButton
            onPress={handleAutoLayout}
            isDisabled={!activeWorkflow || nodes.length === 0}
            aria-label={t('workflows.autoLayoutAria')}
          >
            <Layout />
            <Text>{t('workflows.autoLayoutLabel')}</Text>
          </ActionButton>

          <ActionButton
            onPress={() => void workflowsQuery.refetch()}
            isDisabled={workflowsQuery.isFetching}
            aria-label={t('workflows.refreshAria')}
          >
            <Refresh />
          </ActionButton>

          <Button
            variant="accent"
            isPending={executeMutation.isPending}
            isDisabled={!activeWorkflow?.executable || executeMutation.isPending}
            onPress={() => {
              if (activeWorkflow) {
                executeMutation.mutate(activeWorkflow.workflow);
              }
            }}
          >
            <Play />
            <Text>{t('workflows.executeButton')}</Text>
          </Button>
        </div>
      </header>

      {workflowProblems.length > 0 || unavailablePeerEntries.length > 0 ? (
        <div className={bannerStack}>
          {workflowProblems.length > 0 ? (
            <InlineAlert variant="negative">
              <Heading>
                {t('workflows.problemsHeading', { count: workflowProblems.length })}
              </Heading>
              <Content>
                <ul className="lth-compact-list">
                  {workflowProblems.map((problem) => (
                    <li
                      key={`${problem.nodeId ?? 'wf'}:${problem.nodeType ?? ''}:${problem.pluginId ?? ''}:${problem.reason}`}
                    >
                      {problem.nodeId ? <code>{problem.nodeId}</code> : null}
                      {problem.nodeType ? ` (${problem.nodeType})` : null}
                      {problem.pluginId ? ` [${problem.pluginId}]` : null}
                      {problem.nodeId || problem.nodeType ? ': ' : ''}
                      {problem.reason}
                    </li>
                  ))}
                </ul>
              </Content>
            </InlineAlert>
          ) : null}

          {unavailablePeerEntries.length > 0 ? (
            <InlineAlert variant="notice">
              <Heading>{t('workflows.unavailablePeersHeading')}</Heading>
              <Content>
                <ul className="lth-compact-list">
                  {unavailablePeerEntries.map(([peer, reason]) => (
                    <li key={peer}>
                      <code>{peer}</code>: {reason}
                    </li>
                  ))}
                </ul>
              </Content>
            </InlineAlert>
          ) : null}
        </div>
      ) : null}

      <div className={workspaceSplit}>
        <div className={canvasStage}>
          {!activeWorkflow ? (
            <div className={centerState}>
              <Layers />
              <Heading level={2} styles={style({ margin: 0 })}>
                {t('workflows.emptyHeading')}
              </Heading>
              <Text>{t('workflows.emptyBody')}</Text>
            </div>
          ) : (
            <ReactFlow
              key={activeWorkflow.workflow}
              nodes={nodes}
              edges={edges}
              nodeTypes={nodeTypes}
              className={colorScheme}
              onNodesChange={handleNodesChange}
              nodesDraggable
              nodesConnectable={false}
              edgesFocusable={false}
              deleteKeyCode={null}
              minZoom={0.2}
              maxZoom={1.75}
              fitView
              fitViewOptions={{ padding: 0.16 }}
              proOptions={{ hideAttribution: true }}
            >
              <Background variant={BackgroundVariant.Dots} gap={18} size={1} />
              <Controls showInteractive={false} />
              <MiniMap pannable zoomable />
            </ReactFlow>
          )}
        </div>
      </div>

      {drawerOpen && (executionResult || executionError) ? (
        <section className={outputDrawer} aria-label={t('workflows.output.sectionAria')}>
          <div className={outputHeader}>
            <div className={toolbarGroup}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                {t('workflows.output.title')}
              </Heading>
              {executionResult ? (
                <>
                  <Badge variant="positive" fillStyle="subtle">
                    {t('workflows.output.outputsCount', { count: executionResult.outputs.length })}
                  </Badge>
                  <Badge variant="neutral" fillStyle="subtle">
                    {t('workflows.output.progressCount', {
                      count: executionResult.progress.length,
                    })}
                  </Badge>
                </>
              ) : null}
            </div>
            <ActionButton isQuiet size="S" onPress={() => setDrawerOpen(false)}>
              {t('common.hide')}
            </ActionButton>
          </div>

          {executionError ? (
            <InlineAlert variant="negative">
              <Heading>{t('workflows.output.failedHeading')}</Heading>
              <Content>{executionError}</Content>
            </InlineAlert>
          ) : null}

          {executionResult ? (
            <div className={outputGrid}>
              <div className="lth-drawer-panel">
                <Heading level={4} styles={style({ margin: 0, font: 'heading-2xs' })}>
                  {t('workflows.output.nodeProgress')}
                </Heading>
                <Divider />
                {executionResult.progress.length === 0 ? (
                  <Text>{t('workflows.output.noProgress')}</Text>
                ) : (
                  <div className="lth-progress-list">
                    {executionResult.progress.map((item) => (
                      <div
                        key={`${item.nodeId}:${item.state}:${item.messageKey ?? ''}:${item.instance ?? ''}:${item.reference?.key ?? ''}:${item.detail ?? ''}`}
                        className="lth-progress-item"
                      >
                        <code>{item.nodeId}</code>
                        <Badge
                          size="S"
                          variant={
                            item.state.toLowerCase().includes('fail') ||
                            item.state.toLowerCase().includes('error')
                              ? 'negative'
                              : item.state.toLowerCase().includes('complete') ||
                                  item.state.toLowerCase().includes('done')
                                ? 'positive'
                                : 'informative'
                          }
                          fillStyle="subtle"
                        >
                          {item.state}
                        </Badge>
                        {item.instance ? (
                          <span className="lth-muted-inline">@{item.instance}</span>
                        ) : null}
                        {item.detail ? (
                          <span className="lth-muted-inline">{item.detail}</span>
                        ) : null}
                      </div>
                    ))}
                  </div>
                )}
              </div>

              <div className="lth-drawer-panel">
                <Heading level={4} styles={style({ margin: 0, font: 'heading-2xs' })}>
                  {t('workflows.output.outputPackets')}
                </Heading>
                <Divider />
                {executionResult.outputs.length === 0 ? (
                  <Text>{t('workflows.output.noOutputs')}</Text>
                ) : (
                  <pre className="lth-json-pre">
                    {JSON.stringify(
                      executionResult.outputs.map((item) => ({
                        reference: item.reference,
                        payload: item.payload,
                      })),
                      null,
                      2,
                    )}
                  </pre>
                )}
              </div>
            </div>
          ) : null}
        </section>
      ) : null}
    </div>
  );
}

export function WorkflowsView({ clusterId }: WorkflowsViewProps) {
  return (
    <ReactFlowProvider>
      <WorkflowsCanvasInner clusterId={clusterId} />
    </ReactFlowProvider>
  );
}
