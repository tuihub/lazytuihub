import { ActionButton, Badge, StatusLight } from '@react-spectrum/s2';
import ChevronDown from '@react-spectrum/s2/icons/ChevronDown';
import ChevronRight from '@react-spectrum/s2/icons/ChevronRight';
import Delete from '@react-spectrum/s2/icons/Delete';
import { Handle, type Node, type NodeProps, Position } from '@xyflow/react';
import { useState } from 'react';
import { useHostI18n } from '../i18n';
import type {
  WorkflowNodeDescriptor,
  WorkflowPlannedNode,
  WorkflowPortDescriptor,
  WorkflowProblem,
} from '../types/api';

interface WorkflowCanvasNodeData extends Record<string, unknown> {
  nodeId: string;
  nodeType: string;
  pluginId: string | null;
  requiredResources: string[];
  settingsText: string;
  settingsError: string | null;
  descriptor: WorkflowNodeDescriptor | null;
  planned: WorkflowPlannedNode | null;
  problems: WorkflowProblem[];
  fallbackInputs: WorkflowPortDescriptor[];
  fallbackOutputs: WorkflowPortDescriptor[];
  onSettingsTextChange: (nodeId: string, nextText: string) => void;
  onDeleteNode: (nodeId: string) => void;
}

export type WorkflowCanvasNode = Node<WorkflowCanvasNodeData, 'workflowNode'>;

function shortTypeName(fullType: string): string {
  const genericIndex = fullType.indexOf('`');
  const trimmed = genericIndex >= 0 ? fullType.slice(0, genericIndex) : fullType;
  const parts = trimmed.split('.');
  return parts[parts.length - 1] ?? fullType;
}

export function WorkflowNodeCard({ data, selected }: NodeProps<WorkflowCanvasNode>) {
  const { t } = useHostI18n();
  const [settingsExpanded, setSettingsExpanded] = useState(
    () => data.settingsText.trim() !== '{}' && data.settingsText.trim().length > 0,
  );

  const isAvailable = data.descriptor !== null;
  const hasProblems = data.problems.length > 0 || !isAvailable;
  const inputs = data.descriptor ? data.descriptor.inputs : data.fallbackInputs;
  const outputs = data.descriptor ? data.descriptor.outputs : data.fallbackOutputs;
  const ownerLabel =
    data.descriptor?.ownerPlugin ??
    data.pluginId ??
    data.descriptor?.module ??
    t('workflows.node.unregistered');

  return (
    <div
      className={`lth-wf-node${selected ? ' is-selected' : ''}${hasProblems ? ' has-problem' : ''}`}
    >
      <div className="lth-wf-node-header">
        <div className="lth-wf-node-title-wrap">
          <StatusLight
            size="S"
            variant={hasProblems ? 'negative' : 'positive'}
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

        <div className="lth-wf-node-actions nodrag">
          <ActionButton
            size="XS"
            isQuiet
            aria-label={t('workflows.node.removeAria', { nodeId: data.nodeId })}
            onPress={() => data.onDeleteNode(data.nodeId)}
          >
            <Delete />
          </ActionButton>
        </div>
      </div>

      <div className="lth-wf-node-meta">
        <Badge variant={isAvailable ? 'neutral' : 'negative'} fillStyle="subtle" size="S">
          {ownerLabel}
        </Badge>
        {data.planned ? (
          <Badge variant="informative" fillStyle="subtle" size="S">
            {data.planned.instance} · {data.planned.executionMode}
          </Badge>
        ) : null}
        {data.descriptor?.requiredResource ? (
          <Badge variant="notice" fillStyle="subtle" size="S">
            {t('workflows.node.requiredPrefix', { resource: data.descriptor.requiredResource })}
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
                className="lth-wf-handle lth-wf-handle-in"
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
                className="lth-wf-handle lth-wf-handle-out"
              />
            </div>
          ))}
        </div>
      </div>

      <div className="lth-wf-settings nodrag">
        <button
          type="button"
          className="lth-wf-settings-toggle nodrag"
          onClick={() => setSettingsExpanded((open) => !open)}
        >
          {settingsExpanded ? <ChevronDown /> : <ChevronRight />}
          <span>{t('workflows.node.settingsJson')}</span>
          {data.settingsError ? (
            <span className="lth-wf-settings-error-dot">{t('workflows.node.invalidJson')}</span>
          ) : null}
        </button>

        {settingsExpanded ? (
          <div className="lth-wf-settings-body nodrag nowheel">
            <textarea
              className="lth-wf-settings-textarea nodrag nowheel"
              aria-label={t('workflows.node.settingsAria', { nodeId: data.nodeId })}
              value={data.settingsText}
              onChange={(event) => data.onSettingsTextChange(data.nodeId, event.target.value)}
              spellCheck={false}
              rows={4}
            />
            {data.settingsError ? (
              <div className="lth-wf-settings-error">{data.settingsError}</div>
            ) : null}
          </div>
        ) : null}
      </div>
    </div>
  );
}
