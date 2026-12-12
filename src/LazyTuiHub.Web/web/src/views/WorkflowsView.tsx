import {
  ActionButton,
  Badge,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  DialogContainer,
  Divider,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  ProgressCircle,
  StatusLight,
  Text,
  TextField,
} from '@react-spectrum/s2';
import Add from '@react-spectrum/s2/icons/Add';
import Layers from '@react-spectrum/s2/icons/Layers';
import Layout from '@react-spectrum/s2/icons/Layout';
import Play from '@react-spectrum/s2/icons/Play';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import SaveFloppy from '@react-spectrum/s2/icons/SaveFloppy';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  addEdge,
  Background,
  BackgroundVariant,
  type Connection,
  Controls,
  type Edge,
  type EdgeChangeset,
  MarkerType,
  MiniMap,
  type NodeChangeset,
  type NodeTypes,
  ReactFlow,
  ReactFlowProvider,
} from '@xyflow/react';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { type HostTranslateFn, useHostI18n } from '../i18n';
import { formatHostError } from '../services/apiClient';
import { executeWorkflow, inspectWorkflowCatalog, saveWorkflow } from '../services/controlApi';
import { notifyHost, useShellStore } from '../state/shellStore';
import type {
  WorkflowConnection,
  WorkflowDefinition,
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

  // Fallback for cyclic or disconnected components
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

function parseNodeSettings(
  text: string,
  t: HostTranslateFn,
  locale: string,
): {
  value: Record<string, unknown> | null;
  error: string | null;
} {
  try {
    const parsed: unknown = JSON.parse(text);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
      return { value: null, error: t('workflows.error.settingsObject') };
    }
    return { value: parsed as Record<string, unknown>, error: null };
  } catch (error) {
    return {
      value: null,
      error: formatHostError(error, t, t('workflows.error.invalidJsonSyntax'), locale),
    };
  }
}

function WorkflowsCanvasInner({ clusterId }: WorkflowsViewProps) {
  const { locale, t } = useHostI18n();
  const colorScheme = useShellStore((state) => state.colorScheme);
  const queryClient = useQueryClient();

  const workflowsQuery = useQuery({
    queryKey: ['host-workflows'],
    queryFn: inspectWorkflowCatalog,
    retry: false,
  });

  const [selectedName, setSelectedName] = useState<string | null>(null);
  const [nodes, setNodes] = useState<WorkflowCanvasNode[]>([]);
  const [edges, setEdges] = useState<Edge[]>([]);
  const [bufferCapacity, setBufferCapacity] = useState<number>(16);
  const [dirty, setDirty] = useState(false);
  const [addNodeType, setAddNodeType] = useState<string>('');
  const [createDialogOpen, setCreateDialogOpen] = useState(false);
  const [newWorkflowName, setNewWorkflowName] = useState('');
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

  useEffect(() => {
    if (!addNodeType && (workflowsQuery.data?.nodes.length ?? 0) > 0) {
      setAddNodeType(workflowsQuery.data?.nodes[0].type ?? '');
    }
  }, [addNodeType, workflowsQuery.data?.nodes]);

  const handleSettingsTextChange = useCallback(
    (nodeId: string, nextText: string) => {
      const parsed = parseNodeSettings(nextText, t, locale);
      setNodes((prev) =>
        prev.map((node) =>
          node.id === nodeId
            ? {
                ...node,
                data: {
                  ...node.data,
                  settingsText: nextText,
                  settingsError: parsed.error,
                },
              }
            : node,
        ),
      );
      setDirty(true);
    },
    [locale, t],
  );

  const handleDeleteNode = useCallback((nodeId: string) => {
    setNodes((prev) => prev.filter((node) => node.id !== nodeId));
    setEdges((prev) => prev.filter((edge) => edge.source !== nodeId && edge.target !== nodeId));
    setDirty(true);
  }, []);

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
            settingsError: null,
            descriptor,
            planned: plannedById.get(pipelineNode.id) ?? null,
            problems: nodeProblems,
            fallbackInputs: fallbackPorts.inputs,
            fallbackOutputs: fallbackPorts.outputs,
            onSettingsTextChange: handleSettingsTextChange,
            onDeleteNode: handleDeleteNode,
          },
        };
      });

      setNodes(canvasNodes);
      setEdges(buildCanvasEdges(def.connections));
      setBufferCapacity(def.bufferCapacity > 0 ? def.bufferCapacity : 16);
      setDirty(false);
    },
    [clusterId, descriptorsByType, handleDeleteNode, handleSettingsTextChange],
  );

  useEffect(() => {
    if (!activeWorkflow) {
      setNodes([]);
      setEdges([]);
      setDirty(false);
      lastLoadedRef.current = null;
      return;
    }
    const signature = JSON.stringify({
      workflow: activeWorkflow.workflow,
      definition: activeWorkflow.definition,
      problems: activeWorkflow.problems,
      plan: activeWorkflow.plan,
    });
    if (dirty && lastLoadedRef.current?.name === activeWorkflow.workflow) {
      return;
    }
    if (
      lastLoadedRef.current?.name !== activeWorkflow.workflow ||
      lastLoadedRef.current.signature !== signature
    ) {
      lastLoadedRef.current = { name: activeWorkflow.workflow, signature };
      hydrateFromWorkflow(activeWorkflow);
    }
  }, [activeWorkflow, dirty, hydrateFromWorkflow]);

  const handleSelectWorkflow = (name: string) => {
    setSelectedName(name);
    setExecutionResult(null);
    setExecutionError(null);
    setDirty(false);
    lastLoadedRef.current = null;
    const found = workflows.find((wf) => wf.workflow === name);
    if (found) {
      hydrateFromWorkflow(found);
    }
  };

  const handleNodesChange = useCallback(
    (changes: NodeChangeset<WorkflowCanvasNode>) => {
      const positionChanges = changes.getByType('position');
      const removeChanges = changes.getByType('remove');
      setNodes((prev) => {
        const updated = changes.applyTo(prev);
        if (activeWorkflow && positionChanges.some((change) => !change.dragging)) {
          writeStoredPositions(clusterId, activeWorkflow.workflow, updated);
        }
        return updated;
      });
      if (removeChanges.length > 0) {
        setDirty(true);
      }
    },
    [activeWorkflow, clusterId],
  );

  const handleEdgesChange = useCallback((changes: EdgeChangeset<Edge>) => {
    const removeChanges = changes.getByType('remove');
    setEdges((prev) => changes.applyTo(prev));
    if (removeChanges.length > 0) {
      setDirty(true);
    }
  }, []);

  const handleConnect = useCallback((connection: Connection) => {
    if (!connection.source || !connection.target) {
      return;
    }
    const sourcePort = connection.sourceHandle ?? 'output';
    const targetPort = connection.targetHandle ?? 'input';
    setEdges((prev) => {
      const duplicate = prev.some(
        (existing) =>
          existing.source === connection.source &&
          existing.sourceHandle === sourcePort &&
          existing.target === connection.target &&
          existing.targetHandle === targetPort,
      );
      if (duplicate) {
        return prev;
      }
      const edgeId = makeEdgeId(connection.source, sourcePort, connection.target, targetPort);
      return addEdge(
        {
          ...connection,
          id: edgeId,
          sourceHandle: sourcePort,
          targetHandle: targetPort,
          type: 'smoothstep',
          markerEnd: { type: MarkerType.ArrowClosed },
        },
        prev,
      );
    });
    setDirty(true);
  }, []);

  const handleAddNode = () => {
    if (!addNodeType || !activeWorkflow) {
      return;
    }
    const descriptor = descriptorsByType.get(addNodeType) ?? null;
    const baseId = addNodeType.replace(/[^a-zA-Z0-9_-]+/g, '-');
    const existingIds = new Set(nodes.map((node) => node.id));
    let suffix = 1;
    let candidateId = `${baseId}-${suffix}`;
    while (existingIds.has(candidateId)) {
      suffix += 1;
      candidateId = `${baseId}-${suffix}`;
    }

    const maxX = nodes.reduce((acc, node) => Math.max(acc, node.position.x), 48);
    const nextNode: WorkflowCanvasNode = {
      id: candidateId,
      type: 'workflowNode',
      position: {
        x: nodes.length === 0 ? 64 : maxX + 320,
        y: 64 + (nodes.length % 3) * 140,
      },
      data: {
        nodeId: candidateId,
        nodeType: addNodeType,
        pluginId: descriptor?.ownerPlugin ?? null,
        requiredResources: descriptor?.requiredResource ? [descriptor.requiredResource] : [],
        settingsText: '{}',
        settingsError: null,
        descriptor,
        planned: null,
        problems: [],
        fallbackInputs: [],
        fallbackOutputs: [],
        onSettingsTextChange: handleSettingsTextChange,
        onDeleteNode: handleDeleteNode,
      },
    };

    setNodes((prev) => {
      const next = [...prev, nextNode];
      writeStoredPositions(clusterId, activeWorkflow.workflow, next);
      return next;
    });
    setDirty(true);
  };

  const handleAutoLayout = () => {
    if (!activeWorkflow) {
      return;
    }
    const currentWorkflowNodes: WorkflowNode[] = nodes.map((node) => ({
      id: node.id,
      type: node.data.nodeType,
      pluginId: node.data.pluginId,
      requiredResources: node.data.requiredResources,
      settingsJson: '{}',
    }));
    const currentConnections: WorkflowConnection[] = edges.map((edge) => ({
      source: edge.source,
      sourcePort: edge.sourceHandle ?? 'output',
      target: edge.target,
      targetPort: edge.targetHandle ?? 'input',
    }));
    const positions = computeAutoLayout(currentWorkflowNodes, currentConnections);
    setNodes((prev) => {
      const next = prev.map((node) => ({
        ...node,
        position: positions[node.id] ?? node.position,
      }));
      writeStoredPositions(clusterId, activeWorkflow.workflow, next);
      return next;
    });
  };

  const serializeDefinition = (workflowName: string): WorkflowDefinition => {
    const workflowNodes: WorkflowNode[] = [];
    for (const node of nodes) {
      const parsed = parseNodeSettings(node.data.settingsText, t, locale);
      if (parsed.error || !parsed.value) {
        throw new Error(
          t('workflows.error.nodeInvalidSettings', {
            nodeId: node.id,
            detail: parsed.error ?? t('workflows.error.invalidJsonSyntax'),
          }),
        );
      }
      workflowNodes.push({
        id: node.id,
        type: node.data.nodeType,
        pluginId: node.data.pluginId,
        requiredResources: [...node.data.requiredResources],
        settingsJson: JSON.stringify(parsed.value),
      });
    }

    const workflowConnections: WorkflowConnection[] = edges.map((edge) => ({
      source: edge.source,
      sourcePort: edge.sourceHandle ?? 'output',
      target: edge.target,
      targetPort: edge.targetHandle ?? 'input',
    }));

    return {
      workflow: workflowName,
      nodes: workflowNodes,
      connections: workflowConnections,
      bufferCapacity,
    };
  };

  const saveMutation = useMutation({
    mutationFn: async (workflowName: string) => {
      const definition = serializeDefinition(workflowName);
      return saveWorkflow(definition);
    },
    onSuccess: (updated) => {
      writeStoredPositions(clusterId, updated.workflow, nodes);
      setDirty(false);
      lastLoadedRef.current = null;
      void queryClient.invalidateQueries({ queryKey: ['host-workflows'] });
      notifyHost({
        tone: 'positive',
        title: t('workflows.toast.savedTitle'),
        description: t('workflows.toast.savedDesc', {
          workflow: updated.workflow,
          count: updated.definition.nodes.length,
        }),
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: t('workflows.toast.saveFailedTitle'),
        description: formatHostError(error, t, t('workflows.toast.saveFailedFallback'), locale),
      });
    },
  });

  const createWorkflowMutation = useMutation({
    mutationFn: async (name: string) => {
      const trimmed = name.trim();
      if (!trimmed) {
        throw new Error(t('workflows.error.nameRequired'));
      }
      const emptyDef: WorkflowDefinition = {
        workflow: trimmed,
        nodes: [],
        connections: [],
        bufferCapacity: 16,
      };
      return saveWorkflow(emptyDef);
    },
    onSuccess: (created) => {
      setCreateDialogOpen(false);
      setNewWorkflowName('');
      setSelectedName(created.workflow);
      lastLoadedRef.current = null;
      void queryClient.invalidateQueries({ queryKey: ['host-workflows'] });
      notifyHost({
        tone: 'positive',
        title: t('workflows.toast.createdTitle'),
        description: t('workflows.toast.createdDesc', { workflow: created.workflow }),
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: t('workflows.toast.createFailedTitle'),
        description: formatHostError(error, t, t('workflows.toast.createFailedFallback'), locale),
      });
    },
  });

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

  const hasInvalidSettings = nodes.some((node) => node.data.settingsError !== null);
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
            styles={style({ minWidth: '[220px]' })}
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

          <ActionButton onPress={() => setCreateDialogOpen(true)}>
            <Add />
            <Text>{t('workflows.newButton')}</Text>
          </ActionButton>

          {activeWorkflow ? (
            <StatusLight variant={activeWorkflow.executable ? 'positive' : 'negative'}>
              {activeWorkflow.executable
                ? t('workflows.status.executable')
                : t('workflows.status.blocked')}
            </StatusLight>
          ) : null}
          {dirty ? (
            <Badge variant="notice" fillStyle="subtle">
              {t('workflows.unsavedBadge')}
            </Badge>
          ) : null}
        </div>

        <div className={toolbarGroup}>
          <Picker
            label={t('workflows.addNodeLabel')}
            placeholder={t('workflows.addNodePlaceholder')}
            selectedKey={addNodeType || null}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                setAddNodeType(key);
              }
            }}
            isDisabled={!activeWorkflow || (workflowsQuery.data?.nodes.length ?? 0) === 0}
            styles={style({ minWidth: '[220px]' })}
          >
            {(workflowsQuery.data?.nodes ?? []).map((descriptor) => (
              <PickerItem key={descriptor.type} id={descriptor.type} textValue={descriptor.type}>
                {descriptor.type}
              </PickerItem>
            ))}
          </Picker>

          <ActionButton onPress={handleAddNode} isDisabled={!activeWorkflow || !addNodeType}>
            <Add />
            <Text>{t('common.add')}</Text>
          </ActionButton>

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
            variant="secondary"
            isPending={saveMutation.isPending}
            isDisabled={!activeWorkflow || !dirty || hasInvalidSettings || saveMutation.isPending}
            onPress={() => {
              if (activeWorkflow) {
                saveMutation.mutate(activeWorkflow.workflow);
              }
            }}
          >
            <SaveFloppy />
            <Text>{t('common.save')}</Text>
          </Button>

          <Button
            variant="accent"
            isPending={executeMutation.isPending}
            isDisabled={!activeWorkflow?.executable || dirty || executeMutation.isPending}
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
              <Button variant="accent" onPress={() => setCreateDialogOpen(true)}>
                {t('workflows.createButton')}
              </Button>
            </div>
          ) : (
            <ReactFlow
              key={activeWorkflow.workflow}
              nodes={nodes}
              edges={edges}
              nodeTypes={nodeTypes}
              className={colorScheme}
              onNodesChange={handleNodesChange}
              onEdgesChange={handleEdgesChange}
              onConnect={handleConnect}
              deleteKeyCode={['Backspace', 'Delete']}
              minZoom={0.2}
              maxZoom={1.75}
              fitView
              fitViewOptions={{ padding: 0.16 }}
              proOptions={{ hideAttribution: true }}
            >
              <Background variant={BackgroundVariant.Dots} gap={18} size={1} />
              <Controls />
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
                        key={`${item.nodeId}:${item.state}:${item.messageKey ?? ''}:${item.instance ?? ''}:${item.detail ?? ''}`}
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

      <DialogContainer onDismiss={() => setCreateDialogOpen(false)}>
        {createDialogOpen ? (
          <Dialog size="S">
            <Heading slot="title">{t('workflows.createDialog.title')}</Heading>
            <Content>
              <TextField
                label={t('workflows.createDialog.nameLabel')}
                value={newWorkflowName}
                onChange={setNewWorkflowName}
                placeholder={t('workflows.createDialog.namePlaceholder')}
                autoFocus
                isRequired
                styles={style({ width: 'full' })}
              />
            </Content>
            <ButtonGroup>
              <Button variant="secondary" onPress={() => setCreateDialogOpen(false)}>
                {t('common.cancel')}
              </Button>
              <Button
                variant="accent"
                isPending={createWorkflowMutation.isPending}
                isDisabled={!newWorkflowName.trim() || createWorkflowMutation.isPending}
                onPress={() => createWorkflowMutation.mutate(newWorkflowName)}
              >
                {t('common.create')}
              </Button>
            </ButtonGroup>
          </Dialog>
        ) : null}
      </DialogContainer>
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
