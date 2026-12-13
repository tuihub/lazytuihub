import { Badge, Divider, Heading, Text } from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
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
import { useShellStore } from '../state/shellStore';
import type {
  WorkflowConnection,
  WorkflowNode,
  WorkflowNodeDescriptor,
  WorkflowNodeProgress,
  WorkflowOutputItem,
  WorkflowOverview,
  WorkflowPortDescriptor,
} from '../types/api';
import {
  type WorkflowCanvasNode,
  WorkflowNodeCard,
  type WorkflowNodeRuntimeSummary,
} from './WorkflowNodeCard';

type StoredPositions = Record<string, { x: number; y: number }>;

const nodeTypes: NodeTypes = {
  workflowNode: WorkflowNodeCard,
};

const outputGridMulti = style({
  display: 'grid',
  gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))',
  gap: 12,
});

const outputGridSingle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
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

export function writeStoredWorkflowPositions(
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

export function computeWorkflowAutoLayout(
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

export function summarizeRuntimeProgress(
  progress?: readonly WorkflowNodeProgress[],
): Map<string, WorkflowNodeRuntimeSummary> {
  const map = new Map<string, WorkflowNodeRuntimeSummary>();
  if (!progress || progress.length === 0) {
    return map;
  }

  const byNode = new Map<string, WorkflowNodeProgress[]>();
  for (const item of progress) {
    const list = byNode.get(item.nodeId) ?? [];
    list.push(item);
    byNode.set(item.nodeId, list);
  }

  for (const [nodeId, events] of byNode.entries()) {
    const instances: string[] = [];
    let detail: string | null = null;
    let hasFailure = false;
    let hasCompleted = false;
    let hasCanceled = false;

    for (const ev of events) {
      if (ev.instance && !instances.includes(ev.instance)) {
        instances.push(ev.instance);
      }
      if (ev.detail && ev.detail.trim().length > 0) {
        detail = ev.detail.trim();
      }
      const lower = ev.state.toLowerCase();
      if (lower.includes('fail') || lower.includes('error')) {
        hasFailure = true;
      }
      if (lower.includes('complete') || lower.includes('done') || lower.includes('deliver')) {
        hasCompleted = true;
      }
      if (lower.includes('cancel')) {
        hasCanceled = true;
      }
    }

    const lastState = events[events.length - 1]?.state ?? 'running';
    const lastLower = lastState.toLowerCase();
    let status: WorkflowNodeRuntimeSummary['status'] = 'running';
    if (hasFailure || (lastLower.includes('unavailable') && !hasCompleted)) {
      status = 'failed';
    } else if (hasCanceled && !hasCompleted) {
      status = 'canceled';
    } else if (hasCompleted) {
      status = 'completed';
    }

    map.set(nodeId, {
      status,
      lastStateLabel: lastState,
      instances,
      eventCount: events.length,
      detail,
    });
  }

  return map;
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

export function buildWorkflowCanvasGraph(
  workflow: WorkflowOverview,
  descriptorsByType: ReadonlyMap<string, WorkflowNodeDescriptor>,
  clusterId?: string,
  progress?: readonly WorkflowNodeProgress[],
): { nodes: WorkflowCanvasNode[]; edges: Edge[] } {
  const def = workflow.definition;
  const savedPositions = clusterId ? readStoredPositions(clusterId, workflow.workflow) : {};
  const autoPositions = computeWorkflowAutoLayout(def.nodes, def.connections);
  const plannedById = new Map(
    (workflow.plan?.nodes ?? []).map((plannedNode) => [plannedNode.id, plannedNode]),
  );
  const runtimeById = summarizeRuntimeProgress(progress);

  const nodes: WorkflowCanvasNode[] = def.nodes.map((pipelineNode) => {
    const descriptor = descriptorsByType.get(pipelineNode.type) ?? null;
    const fallbackPorts = buildFallbackPorts(pipelineNode.id, def.connections);
    const nodeProblems = workflow.problems.filter((problem) => problem.nodeId === pipelineNode.id);
    const boundaryInputs = def.inputs
      .filter((port) => port.node === pipelineNode.id)
      .map((port) => port.port);
    const boundaryOutputs = def.outputs
      .filter((port) => port.node === pipelineNode.id)
      .map((port) => port.port);
    const position = savedPositions[pipelineNode.id] ??
      autoPositions[pipelineNode.id] ?? { x: 64, y: 64 };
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
        runtime: runtimeById.get(pipelineNode.id) ?? null,
      },
    };
  });

  const edges: Edge[] = def.connections.map((edge) => {
    const traversed = runtimeById.has(edge.source) && runtimeById.has(edge.target);
    return {
      id: `${edge.source}:${edge.sourcePort}->${edge.target}:${edge.targetPort}`,
      source: edge.source,
      sourceHandle: edge.sourcePort,
      target: edge.target,
      targetHandle: edge.targetPort,
      type: 'smoothstep',
      animated: false,
      className: traversed ? 'is-traversed' : undefined,
      markerEnd: { type: MarkerType.ArrowClosed },
    };
  });

  return { nodes, edges };
}

interface WorkflowTopologyCanvasProps {
  workflow: WorkflowOverview;
  descriptorsByType: ReadonlyMap<string, WorkflowNodeDescriptor>;
  clusterId?: string;
  layoutRevision?: number;
  showMiniMap?: boolean;
  progress?: readonly WorkflowNodeProgress[];
}

function WorkflowTopologyCanvasInner({
  workflow,
  descriptorsByType,
  clusterId,
  layoutRevision = 0,
  showMiniMap = true,
  progress,
}: WorkflowTopologyCanvasProps) {
  const colorScheme = useShellStore((state) => state.colorScheme);
  const [nodes, setNodes] = useState<WorkflowCanvasNode[]>([]);
  const [edges, setEdges] = useState<Edge[]>([]);
  const lastSignatureRef = useRef<string | null>(null);
  const latestProgressRef = useRef(progress);
  latestProgressRef.current = progress;

  const runtimeById = useMemo(() => summarizeRuntimeProgress(progress), [progress]);

  useEffect(() => {
    const signature = JSON.stringify({
      workflow: workflow.workflow,
      definition: workflow.definition,
      problems: workflow.problems,
      plan: workflow.plan,
      layoutRevision,
    });
    if (lastSignatureRef.current === signature) {
      return;
    }
    lastSignatureRef.current = signature;
    const built = buildWorkflowCanvasGraph(
      workflow,
      descriptorsByType,
      layoutRevision > 0 ? undefined : clusterId,
      latestProgressRef.current,
    );
    if (layoutRevision > 0 && clusterId) {
      writeStoredWorkflowPositions(clusterId, workflow.workflow, built.nodes);
    }
    setNodes(built.nodes);
    setEdges(built.edges);
  }, [clusterId, descriptorsByType, layoutRevision, workflow]);

  // Overlay runtime progress onto existing nodes and edges without resetting user-dragged positions.
  useEffect(() => {
    setNodes((prev) =>
      prev.map((node) => {
        const nextRuntime = runtimeById.get(node.id) ?? null;
        return {
          ...node,
          data: {
            ...node.data,
            runtime: nextRuntime,
          },
        };
      }),
    );
    setEdges((prev) =>
      prev.map((edge) => {
        const traversed = runtimeById.has(edge.source) && runtimeById.has(edge.target);
        return {
          ...edge,
          className: traversed ? 'is-traversed' : undefined,
        };
      }),
    );
  }, [runtimeById]);

  const handleNodesChange = useCallback(
    (changes: NodeChangeset<WorkflowCanvasNode>) => {
      const positionChanges = changes.getByType('position');
      setNodes((prev) => {
        const updated = changes.applyTo(prev);
        if (clusterId && positionChanges.some((change) => !change.dragging)) {
          writeStoredWorkflowPositions(clusterId, workflow.workflow, updated);
        }
        return updated;
      });
    },
    [clusterId, workflow.workflow],
  );

  return (
    <ReactFlow
      key={`${workflow.workflow}:${layoutRevision}`}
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
      {showMiniMap ? <MiniMap pannable zoomable /> : null}
    </ReactFlow>
  );
}

export function WorkflowTopologyCanvas(props: WorkflowTopologyCanvasProps) {
  return (
    <ReactFlowProvider>
      <WorkflowTopologyCanvasInner {...props} />
    </ReactFlowProvider>
  );
}

export function WorkflowOutputSections({
  progress,
  outputs,
  singleColumn = false,
}: {
  progress: readonly WorkflowNodeProgress[];
  outputs: readonly WorkflowOutputItem[];
  singleColumn?: boolean;
}) {
  const { t } = useHostI18n();
  const progressRows = (() => {
    const counts = new Map<string, number>();
    return progress.map((item) => {
      const base = `${item.nodeId}:${item.state}:${item.messageKey ?? ''}:${item.instance ?? ''}:${item.reference?.key ?? ''}:${item.detail ?? ''}`;
      const seen = (counts.get(base) ?? 0) + 1;
      counts.set(base, seen);
      return { key: `${base}#${seen}`, item };
    });
  })();
  const outputRows = (() => {
    const counts = new Map<string, number>();
    return outputs.map((output) => {
      const base = `${output.reference?.type ?? 'out'}:${output.reference?.key ?? ''}:${output.payloadJson}`;
      const seen = (counts.get(base) ?? 0) + 1;
      counts.set(base, seen);
      return { key: `${base}#${seen}`, output };
    });
  })();

  return (
    <div className={singleColumn ? outputGridSingle : outputGridMulti}>
      <div className="lth-drawer-panel">
        <Heading level={4} styles={style({ margin: 0, font: 'heading-2xs' })}>
          {t('workflows.output.nodeProgress')}
        </Heading>
        <Divider />
        {progressRows.length === 0 ? (
          <Text>{t('workflows.output.noProgress')}</Text>
        ) : (
          <div className="lth-progress-list">
            {progressRows.map(({ key, item }) => (
              <div key={key} className="lth-progress-item">
                <code>{item.nodeId}</code>
                <Badge
                  size="S"
                  variant={
                    item.state.toLowerCase().includes('fail') ||
                    item.state.toLowerCase().includes('error')
                      ? 'negative'
                      : item.state.toLowerCase().includes('complete') ||
                          item.state.toLowerCase().includes('done') ||
                          item.state.toLowerCase().includes('deliver')
                        ? 'positive'
                        : 'informative'
                  }
                  fillStyle="subtle"
                >
                  {item.state}
                </Badge>
                {item.instance ? <span className="lth-muted-inline">@{item.instance}</span> : null}
                {item.detail ? <span className="lth-muted-inline">{item.detail}</span> : null}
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
        {outputRows.length === 0 ? (
          <Text>{t('workflows.output.noOutputs')}</Text>
        ) : (
          <div className="lth-output-list">
            {outputRows.map(({ key, output }) => (
              <div key={key} className="lth-output-card">
                {output.reference ? (
                  <div className="lth-output-ref">
                    <Badge size="S" variant="neutral" fillStyle="subtle">
                      {output.reference.type}
                    </Badge>
                    <code>{output.reference.key}</code>
                  </div>
                ) : null}
                <pre className="lth-json-pre">{JSON.stringify(output.payload, null, 2)}</pre>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
