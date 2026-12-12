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
import { ApiError, hostFetchJson } from '../services/apiClient';
import { notifyHost, useShellStore } from '../state/shellStore';
import type {
  PipelineDefinition,
  PipelineEdge,
  PipelineNode,
  WorkflowDescription,
  WorkflowExecuteResponse,
  WorkflowNodeDescriptor,
  WorkflowPortDescriptor,
  WorkflowsListResponse,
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
  nodes: readonly PipelineNode[],
  edges: readonly PipelineEdge[],
): StoredPositions {
  const incoming = new Map<string, Set<string>>();
  const outgoing = new Map<string, Set<string>>();
  for (const node of nodes) {
    incoming.set(node.id, new Set());
    outgoing.set(node.id, new Set());
  }
  for (const edge of edges) {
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

  const columns = new Map<number, PipelineNode[]>();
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
  edges: readonly PipelineEdge[],
): { inputs: WorkflowPortDescriptor[]; outputs: WorkflowPortDescriptor[] } {
  const inNames = new Set<string>();
  const outNames = new Set<string>();
  for (const edge of edges) {
    if (edge.target === nodeId) {
      inNames.add(edge.targetPort);
    }
    if (edge.source === nodeId) {
      outNames.add(edge.sourcePort);
    }
  }
  return {
    inputs: Array.from(inNames).map((name) => ({ name, dataType: 'unknown', delivery: 'Stream' })),
    outputs: Array.from(outNames).map((name) => ({
      name,
      dataType: 'unknown',
      delivery: 'Stream',
    })),
  };
}

function makeEdgeId(edge: PipelineEdge, index: number): string {
  return `${edge.source}:${edge.sourcePort}->${edge.target}:${edge.targetPort}#${index}`;
}

function buildCanvasEdges(edges: readonly PipelineEdge[]): Edge[] {
  return edges.map((edge, index) => ({
    id: makeEdgeId(edge, index),
    source: edge.source,
    sourceHandle: edge.sourcePort,
    target: edge.target,
    targetHandle: edge.targetPort,
    type: 'smoothstep',
    animated: false,
    markerEnd: { type: MarkerType.ArrowClosed },
  }));
}

function formatSettingsJson(settings: Record<string, unknown> | undefined): string {
  try {
    return JSON.stringify(settings ?? {}, null, 2);
  } catch {
    return '{}';
  }
}

function parseNodeSettings(text: string): {
  value: Record<string, unknown> | null;
  error: string | null;
} {
  try {
    const parsed: unknown = JSON.parse(text);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
      return { value: null, error: 'Settings must be a JSON object.' };
    }
    return { value: parsed as Record<string, unknown>, error: null };
  } catch (error) {
    return {
      value: null,
      error: error instanceof Error ? error.message : 'Invalid JSON syntax.',
    };
  }
}

function WorkflowsCanvasInner({ clusterId }: WorkflowsViewProps) {
  const colorScheme = useShellStore((state) => state.colorScheme);
  const queryClient = useQueryClient();

  const workflowsQuery = useQuery({
    queryKey: ['host-workflows'],
    queryFn: () => hostFetchJson<WorkflowsListResponse>('/api/web/workflows'),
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
  const activeWorkflow: WorkflowDescription | null = useMemo(() => {
    if (workflows.length === 0) {
      return null;
    }
    if (selectedName) {
      const exact = workflows.find((wf) => wf.name === selectedName);
      if (exact) {
        return exact;
      }
    }
    return workflows[0];
  }, [workflows, selectedName]);

  useEffect(() => {
    if (!selectedName && workflows.length > 0) {
      setSelectedName(workflows[0].name);
    }
  }, [selectedName, workflows]);

  useEffect(() => {
    if (!addNodeType && (workflowsQuery.data?.nodes.length ?? 0) > 0) {
      setAddNodeType(workflowsQuery.data?.nodes[0].type ?? '');
    }
  }, [addNodeType, workflowsQuery.data?.nodes]);

  const handleSettingsTextChange = useCallback((nodeId: string, nextText: string) => {
    const parsed = parseNodeSettings(nextText);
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
  }, []);

  const handleDeleteNode = useCallback((nodeId: string) => {
    setNodes((prev) => prev.filter((node) => node.id !== nodeId));
    setEdges((prev) => prev.filter((edge) => edge.source !== nodeId && edge.target !== nodeId));
    setDirty(true);
  }, []);

  const lastLoadedSignatureRef = useRef<string | null>(null);

  const hydrateFromWorkflow = useCallback(
    (workflow: WorkflowDescription, forceResetLayout = false) => {
      const def = workflow.definition;
      const savedPositions = forceResetLayout ? {} : readStoredPositions(clusterId, workflow.name);
      const autoPositions = computeAutoLayout(def.nodes, def.edges);
      const plannedById = new Map(
        (workflow.plan?.nodes ?? []).map((plannedNode) => [plannedNode.id, plannedNode]),
      );

      const canvasNodes: WorkflowCanvasNode[] = def.nodes.map((pipelineNode) => {
        const descriptor = descriptorsByType.get(pipelineNode.type) ?? null;
        const fallbackPorts = buildFallbackPorts(pipelineNode.id, def.edges);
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
            requires: pipelineNode.requires ? [...pipelineNode.requires] : [],
            settingsText: formatSettingsJson(pipelineNode.settings),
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
      setEdges(buildCanvasEdges(def.edges));
      setBufferCapacity(def.bufferCapacity ?? 16);
      setDirty(false);
    },
    [clusterId, descriptorsByType, handleDeleteNode, handleSettingsTextChange],
  );

  useEffect(() => {
    if (!activeWorkflow) {
      setNodes([]);
      setEdges([]);
      setDirty(false);
      lastLoadedSignatureRef.current = null;
      return;
    }
    const signature = JSON.stringify({
      name: activeWorkflow.name,
      definition: activeWorkflow.definition,
      problems: activeWorkflow.problems,
      plan: activeWorkflow.plan,
    });
    if (
      dirty &&
      lastLoadedSignatureRef.current?.startsWith(`{"name":${JSON.stringify(activeWorkflow.name)}`)
    ) {
      return;
    }
    if (signature !== lastLoadedSignatureRef.current) {
      lastLoadedSignatureRef.current = signature;
      hydrateFromWorkflow(activeWorkflow);
    }
  }, [activeWorkflow, dirty, hydrateFromWorkflow]);

  const handleSelectWorkflow = (name: string) => {
    setSelectedName(name);
    setExecutionResult(null);
    setExecutionError(null);
    setDirty(false);
    lastLoadedSignatureRef.current = null;
    const found = workflows.find((wf) => wf.name === name);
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
          writeStoredPositions(clusterId, activeWorkflow.name, updated);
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
      return addEdge(
        {
          ...connection,
          id: `${connection.source}:${sourcePort}->${connection.target}:${targetPort}#${Date.now()}`,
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
        requires: descriptor?.requiredResource ? [descriptor.requiredResource] : [],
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
      writeStoredPositions(clusterId, activeWorkflow.name, next);
      return next;
    });
    setDirty(true);
  };

  const handleAutoLayout = () => {
    if (!activeWorkflow) {
      return;
    }
    const currentPipelineNodes: PipelineNode[] = nodes.map((node) => ({
      id: node.id,
      type: node.data.nodeType,
      settings: {},
    }));
    const currentPipelineEdges: PipelineEdge[] = edges.map((edge) => ({
      source: edge.source,
      sourcePort: edge.sourceHandle ?? 'output',
      target: edge.target,
      targetPort: edge.targetHandle ?? 'input',
    }));
    const positions = computeAutoLayout(currentPipelineNodes, currentPipelineEdges);
    setNodes((prev) => {
      const next = prev.map((node) => ({
        ...node,
        position: positions[node.id] ?? node.position,
      }));
      writeStoredPositions(clusterId, activeWorkflow.name, next);
      return next;
    });
  };

  const serializeDefinition = (workflowName: string): PipelineDefinition => {
    const pipelineNodes: PipelineNode[] = [];
    for (const node of nodes) {
      const parsed = parseNodeSettings(node.data.settingsText);
      if (parsed.error || !parsed.value) {
        throw new Error(`Node '${node.id}' has invalid JSON settings: ${parsed.error}`);
      }
      pipelineNodes.push({
        id: node.id,
        type: node.data.nodeType,
        settings: parsed.value,
        pluginId: node.data.pluginId,
        requires: node.data.requires.length > 0 ? node.data.requires : undefined,
      });
    }

    const pipelineEdges: PipelineEdge[] = edges.map((edge) => ({
      source: edge.source,
      sourcePort: edge.sourceHandle ?? 'output',
      target: edge.target,
      targetPort: edge.targetHandle ?? 'input',
    }));

    return {
      name: workflowName,
      nodes: pipelineNodes,
      edges: pipelineEdges,
      bufferCapacity,
    };
  };

  const saveMutation = useMutation({
    mutationFn: async (workflowName: string) => {
      const definition = serializeDefinition(workflowName);
      return hostFetchJson<WorkflowDescription>(
        `/api/web/workflows/${encodeURIComponent(workflowName)}`,
        {
          method: 'PUT',
          body: JSON.stringify(definition),
        },
      );
    },
    onSuccess: (updated) => {
      writeStoredPositions(clusterId, updated.name, nodes);
      setDirty(false);
      lastLoadedSignatureRef.current = null;
      void queryClient.invalidateQueries({ queryKey: ['host-workflows'] });
      notifyHost({
        tone: 'positive',
        title: 'Workflow saved',
        description: `Saved '${updated.name}' (${updated.definition.nodes.length} nodes).`,
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: 'Failed to save workflow',
        description: error instanceof Error ? error.message : 'Save failed.',
      });
    },
  });

  const createWorkflowMutation = useMutation({
    mutationFn: async (name: string) => {
      const trimmed = name.trim();
      if (!trimmed) {
        throw new Error('Workflow name is required.');
      }
      const emptyDef: PipelineDefinition = {
        name: trimmed,
        nodes: [],
        edges: [],
        bufferCapacity: 16,
      };
      return hostFetchJson<WorkflowDescription>(
        `/api/web/workflows/${encodeURIComponent(trimmed)}`,
        {
          method: 'PUT',
          body: JSON.stringify(emptyDef),
        },
      );
    },
    onSuccess: (created) => {
      setCreateDialogOpen(false);
      setNewWorkflowName('');
      setSelectedName(created.name);
      lastLoadedSignatureRef.current = null;
      void queryClient.invalidateQueries({ queryKey: ['host-workflows'] });
      notifyHost({
        tone: 'positive',
        title: 'Workflow created',
        description: `Created '${created.name}'.`,
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: 'Unable to create workflow',
        description: error instanceof Error ? error.message : 'Create failed.',
      });
    },
  });

  const executeMutation = useMutation({
    mutationFn: async (workflowName: string) =>
      hostFetchJson<WorkflowExecuteResponse>(
        `/api/web/workflows/${encodeURIComponent(workflowName)}/execute`,
        { method: 'POST' },
      ),
    onSuccess: (result) => {
      setExecutionResult(result);
      setExecutionError(null);
      setDrawerOpen(true);
      notifyHost({
        tone: 'positive',
        title: 'Workflow executed',
        description: `'${result.name}' produced ${result.outputs.length} output packet(s).`,
      });
    },
    onError: (error) => {
      const message =
        error instanceof ApiError
          ? error.message
          : error instanceof Error
            ? error.message
            : 'Workflow execution failed.';
      setExecutionError(message);
      setDrawerOpen(true);
      notifyHost({
        tone: 'negative',
        title: 'Workflow execution failed',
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
        <ProgressCircle aria-label="Loading workflows" isIndeterminate />
        <Text>Loading workflow graphs...</Text>
      </div>
    );
  }

  if (workflowsQuery.isError) {
    return (
      <div className={centerState}>
        <div style={{ maxWidth: 540, width: '100%' }}>
          <InlineAlert variant="negative">
            <Heading>Unable to load workflows</Heading>
            <Content>
              {workflowsQuery.error instanceof ApiError
                ? workflowsQuery.error.message
                : workflowsQuery.error instanceof Error
                  ? workflowsQuery.error.message
                  : 'Workflow list request failed.'}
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
            label="Workflow"
            placeholder="Select workflow"
            selectedKey={activeWorkflow?.name ?? null}
            onSelectionChange={(key) => {
              if (typeof key === 'string') {
                handleSelectWorkflow(key);
              }
            }}
            styles={style({ minWidth: '[220px]' })}
          >
            {workflows.map((wf) => (
              <PickerItem key={wf.name} id={wf.name} textValue={wf.name}>
                {wf.name}
                {wf.problems.length > 0
                  ? ` (${wf.problems.length} issue${wf.problems.length > 1 ? 's' : ''})`
                  : ''}
              </PickerItem>
            ))}
          </Picker>

          <ActionButton onPress={() => setCreateDialogOpen(true)}>
            <Add />
            <Text>New</Text>
          </ActionButton>

          {activeWorkflow ? (
            <StatusLight variant={activeWorkflow.executable ? 'positive' : 'negative'}>
              {activeWorkflow.executable ? 'Executable' : 'Blocked'}
            </StatusLight>
          ) : null}
          {dirty ? (
            <Badge variant="notice" fillStyle="subtle">
              Unsaved changes
            </Badge>
          ) : null}
        </div>

        <div className={toolbarGroup}>
          <Picker
            label="Add node"
            placeholder="Choose node type"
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
            <Text>Add</Text>
          </ActionButton>

          <ActionButton
            onPress={handleAutoLayout}
            isDisabled={!activeWorkflow || nodes.length === 0}
            aria-label="Auto layout graph"
          >
            <Layout />
            <Text>Layout</Text>
          </ActionButton>

          <ActionButton
            onPress={() => void workflowsQuery.refetch()}
            isDisabled={workflowsQuery.isFetching}
            aria-label="Refresh workflows"
          >
            <Refresh />
          </ActionButton>

          <Button
            variant="secondary"
            isPending={saveMutation.isPending}
            isDisabled={!activeWorkflow || !dirty || hasInvalidSettings || saveMutation.isPending}
            onPress={() => {
              if (activeWorkflow) {
                saveMutation.mutate(activeWorkflow.name);
              }
            }}
          >
            <SaveFloppy />
            <Text>Save</Text>
          </Button>

          <Button
            variant="accent"
            isPending={executeMutation.isPending}
            isDisabled={!activeWorkflow?.executable || dirty || executeMutation.isPending}
            onPress={() => {
              if (activeWorkflow) {
                executeMutation.mutate(activeWorkflow.name);
              }
            }}
          >
            <Play />
            <Text>Execute</Text>
          </Button>
        </div>
      </header>

      {workflowProblems.length > 0 || unavailablePeerEntries.length > 0 ? (
        <div className={bannerStack}>
          {workflowProblems.length > 0 ? (
            <InlineAlert variant="negative">
              <Heading>Workflow problems ({workflowProblems.length})</Heading>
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
              <Heading>Unavailable cluster peers</Heading>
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
                No workflows saved yet
              </Heading>
              <Text>Create a workflow graph to connect plugin nodes and execute pipelines.</Text>
              <Button variant="accent" onPress={() => setCreateDialogOpen(true)}>
                Create Workflow
              </Button>
            </div>
          ) : (
            <ReactFlow
              key={activeWorkflow.name}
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
        <section className={outputDrawer} aria-label="Workflow execution output">
          <div className={outputHeader}>
            <div className={toolbarGroup}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
                Execution Output
              </Heading>
              {executionResult ? (
                <>
                  <Badge variant="positive" fillStyle="subtle">
                    {executionResult.outputs.length} output(s)
                  </Badge>
                  <Badge variant="neutral" fillStyle="subtle">
                    {executionResult.progress.length} progress event(s)
                  </Badge>
                </>
              ) : null}
            </div>
            <ActionButton isQuiet size="S" onPress={() => setDrawerOpen(false)}>
              Hide
            </ActionButton>
          </div>

          {executionError ? (
            <InlineAlert variant="negative">
              <Heading>Execution failed</Heading>
              <Content>{executionError}</Content>
            </InlineAlert>
          ) : null}

          {executionResult ? (
            <div className={outputGrid}>
              <div className="lth-drawer-panel">
                <Heading level={4} styles={style({ margin: 0, font: 'heading-2xs' })}>
                  Node Progress
                </Heading>
                <Divider />
                {executionResult.progress.length === 0 ? (
                  <Text>No node progress events recorded.</Text>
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
                  Output Packets
                </Heading>
                <Divider />
                {executionResult.outputs.length === 0 ? (
                  <Text>Workflow finished with no terminal output packets.</Text>
                ) : (
                  <pre className="lth-json-pre">
                    {JSON.stringify(executionResult.outputs, null, 2)}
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
            <Heading slot="title">New Workflow</Heading>
            <Content>
              <TextField
                label="Workflow name"
                value={newWorkflowName}
                onChange={setNewWorkflowName}
                placeholder="e.g. rss-to-articles"
                autoFocus
                isRequired
                styles={style({ width: 'full' })}
              />
            </Content>
            <ButtonGroup>
              <Button variant="secondary" onPress={() => setCreateDialogOpen(false)}>
                Cancel
              </Button>
              <Button
                variant="accent"
                isPending={createWorkflowMutation.isPending}
                isDisabled={!newWorkflowName.trim() || createWorkflowMutation.isPending}
                onPress={() => createWorkflowMutation.mutate(newWorkflowName)}
              >
                Create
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
