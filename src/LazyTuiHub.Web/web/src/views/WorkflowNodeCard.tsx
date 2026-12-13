import { Badge, StatusLight } from '@react-spectrum/s2';
import ChevronDown from '@react-spectrum/s2/icons/ChevronDown';
import ChevronRight from '@react-spectrum/s2/icons/ChevronRight';
import { Handle, type Node, type NodeProps, Position } from '@xyflow/react';
import { useState } from 'react';
import { useHostI18n } from '../i18n';
import type {
  WorkflowNodeDescriptor,
  WorkflowPlannedNode,
  WorkflowPortDescriptor,
  WorkflowProblem,
} from '../types/api';

export interface WorkflowNodeRuntimeSummary {
  status: 'completed' | 'failed' | 'running' | 'canceled';
  lastStateLabel: string;
  instances: string[];
  eventCount: number;
  detail: string | null;
}

interface WorkflowCanvasNodeData extends Record<string, unknown> {
  nodeId: string;
  nodeType: string;
  pluginId: string | null;
  requiredResources: string[];
  settingsText: string;
  descriptor: WorkflowNodeDescriptor | null;
  planned: WorkflowPlannedNode | null;
  problems: WorkflowProblem[];
  boundaryInputs: string[];
  boundaryOutputs: string[];
  fallbackInputs: WorkflowPortDescriptor[];
  fallbackOutputs: WorkflowPortDescriptor[];
  runtime?: WorkflowNodeRuntimeSummary | null;
}

export type WorkflowCanvasNode = Node<WorkflowCanvasNodeData, 'workflowNode'>;

function shortTypeName(fullType: string): string {
  const genericIndex = fullType.indexOf('`');
  const trimmed = genericIndex >= 0 ? fullType.slice(0, genericIndex) : fullType;
  const parts = trimmed.split('.');
  return parts[parts.length - 1] ?? fullType;
}

function runtimeBadgeVariant(
  status: WorkflowNodeRuntimeSummary['status'],
): 'positive' | 'negative' | 'informative' | 'notice' {
  switch (status) {
    case 'completed':
      return 'positive';
    case 'failed':
      return 'negative';
    case 'canceled':
      return 'notice';
    default:
      return 'informative';
  }
}

export function WorkflowNodeCard({ data, selected }: NodeProps<WorkflowCanvasNode>) {
  const { t } = useHostI18n();
  const hasSettings = data.settingsText.trim() !== '{}' && data.settingsText.trim().length > 0;
  const [settingsExpanded, setSettingsExpanded] = useState(hasSettings);

  const isAvailable = data.descriptor !== null;
  const hasProblems = data.problems.length > 0 || !isAvailable;
  const runtime = data.runtime ?? null;
  const inputs = data.descriptor ? data.descriptor.inputs : data.fallbackInputs;
  const outputs = data.descriptor ? data.descriptor.outputs : data.fallbackOutputs;
  const boundaryInSet = new Set(data.boundaryInputs);
  const boundaryOutSet = new Set(data.boundaryOutputs);
  const effectiveRequirements = Array.from(
    new Set([
      ...(data.descriptor?.requiredResource ? [data.descriptor.requiredResource] : []),
      ...data.requiredResources,
    ]),
  );
  const ownerLabel =
    data.descriptor?.ownerPlugin ??
    data.pluginId ??
    data.descriptor?.module ??
    t('workflows.node.unregistered');
  const placementTitle =
    data.planned && data.planned.candidates.length > 1
      ? t('workflows.node.candidatesTitle', { candidates: data.planned.candidates.join(', ') })
      : undefined;

  const statusVariant = hasProblems
    ? 'negative'
    : runtime
      ? runtimeBadgeVariant(runtime.status)
      : 'positive';

  const execClass = runtime ? ` is-exec-${runtime.status}` : '';

  return (
    <div
      className={`lth-wf-node${selected ? ' is-selected' : ''}${hasProblems ? ' has-problem' : ''}${execClass}`}
    >
      <div className="lth-wf-node-header">
        <div className="lth-wf-node-title-wrap">
          <StatusLight
            size="S"
            variant={statusVariant}
            aria-label={
              hasProblems
                ? t('workflows.node.statusProblemAria')
                : t('workflows.node.statusAvailableAria')
            }
          />
          <div className="lth-wf-node-titles">
            <div className="lth-wf-node-id" title={data.nodeId}>
              {data.nodeId}
            </div>
            <div className="lth-wf-node-type" title={data.nodeType}>
              {data.nodeType}
            </div>
          </div>
        </div>
      </div>

      <div className="lth-wf-node-meta">
        <Badge variant={isAvailable ? 'neutral' : 'negative'} fillStyle="subtle" size="S">
          {ownerLabel}
        </Badge>
        {data.planned ? (
          <span title={placementTitle}>
            <Badge variant="informative" fillStyle="subtle" size="S">
              {data.planned.instance} · {data.planned.executionMode}
              {data.planned.candidates.length > 1 ? ` (${data.planned.candidates.length})` : ''}
            </Badge>
          </span>
        ) : null}
        {effectiveRequirements.map((resource) => (
          <Badge key={resource} variant="notice" fillStyle="subtle" size="S">
            {t('workflows.node.requiredPrefix', { resource })}
          </Badge>
        ))}
        {data.boundaryInputs.length > 0 ? (
          <Badge variant="positive" fillStyle="subtle" size="S">
            {t('workflows.node.boundaryInBadge')}
          </Badge>
        ) : null}
        {data.boundaryOutputs.length > 0 ? (
          <Badge variant="positive" fillStyle="subtle" size="S">
            {t('workflows.node.boundaryOutBadge')}
          </Badge>
        ) : null}
      </div>

      {hasProblems ? (
        <div className="lth-wf-node-problems">
          {!isAvailable ? <div>{t('workflows.node.missingDescriptor')}</div> : null}
          {data.problems.map((problem) => (
            <div key={`${problem.nodeId ?? ''}:${problem.nodeType ?? ''}:${problem.reason}`}>
              {problem.reason}
            </div>
          ))}
        </div>
      ) : null}

      <div className="lth-wf-ports">
        <div className="lth-wf-ports-col lth-wf-ports-in">
          {inputs.map((port) => (
            <div key={port.port} className="lth-wf-port-row lth-wf-port-row-in">
              <Handle
                type="target"
                position={Position.Left}
                id={port.port}
                isConnectable={false}
                className={`lth-wf-handle lth-wf-handle-in${boundaryInSet.has(port.port) ? ' is-boundary' : ''}`}
              />
              <span
                className="lth-wf-port-name"
                title={`${port.port}: ${port.dataType} (${port.delivery})`}
              >
                {port.port}
              </span>
              <span className="lth-wf-port-type">{shortTypeName(port.dataType)}</span>
            </div>
          ))}
        </div>

        <div className="lth-wf-ports-col lth-wf-ports-out">
          {outputs.map((port) => (
            <div key={port.port} className="lth-wf-port-row lth-wf-port-row-out">
              <span className="lth-wf-port-type">{shortTypeName(port.dataType)}</span>
              <span
                className="lth-wf-port-name"
                title={`${port.port}: ${port.dataType} (${port.delivery})`}
              >
                {port.port}
              </span>
              <Handle
                type="source"
                position={Position.Right}
                id={port.port}
                isConnectable={false}
                className={`lth-wf-handle lth-wf-handle-out${boundaryOutSet.has(port.port) ? ' is-boundary' : ''}`}
              />
            </div>
          ))}
        </div>
      </div>

      {runtime ? (
        <div className="lth-wf-node-runtime">
          <Badge variant={runtimeBadgeVariant(runtime.status)} fillStyle="subtle" size="S">
            {runtime.lastStateLabel}
          </Badge>
          {runtime.instances.length > 0 ? (
            <code className="lth-wf-node-runtime-instance">@{runtime.instances.join(' → ')}</code>
          ) : null}
          {runtime.eventCount > 1 ? (
            <span className="lth-wf-node-runtime-count">×{runtime.eventCount}</span>
          ) : null}
          {runtime.detail ? (
            <span className="lth-wf-node-runtime-detail" title={runtime.detail}>
              {runtime.detail}
            </span>
          ) : null}
        </div>
      ) : null}

      {hasSettings ? (
        <div className="lth-wf-settings nodrag">
          <button
            type="button"
            className="lth-wf-settings-toggle nodrag"
            onClick={() => setSettingsExpanded((open) => !open)}
          >
            {settingsExpanded ? <ChevronDown /> : <ChevronRight />}
            <span>{t('workflows.node.settingsJson')}</span>
          </button>

          {settingsExpanded ? (
            <div className="lth-wf-settings-body nodrag nowheel">
              <pre className="lth-wf-settings-pre nodrag nowheel">{data.settingsText}</pre>
            </div>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}
