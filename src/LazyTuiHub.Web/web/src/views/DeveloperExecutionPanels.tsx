import {
  Badge,
  Button,
  Content,
  Form,
  Heading,
  InlineAlert,
  StatusLight,
  Text,
  TextField,
} from '@react-spectrum/s2';
import Play from '@react-spectrum/s2/icons/Play';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation } from '@tanstack/react-query';
import { type FormEvent, useMemo, useState } from 'react';
import { useHostI18n } from '../i18n';
import { formatHostError } from '../services/apiClient';
import { executeWorkflow } from '../services/controlApi';
import { notifyHost } from '../state/shellStore';
import type {
  WorkflowBoundaryInput,
  WorkflowExecuteResponse,
  WorkflowNodeDescriptor,
  WorkflowOverview,
} from '../types/api';
import { WorkflowOutputSections } from './WorkflowTopologyCanvas';

export interface WorkflowSessionState {
  boundaryDrafts: Record<string, string>;
  result: WorkflowExecuteResponse | null;
  error: string | null;
}

const panelStack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  width: 'full',
});

const titleGroup = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const headerRow = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 8,
  flexWrap: 'wrap',
});

const workflowNameHeading = style({
  margin: 0,
  font: 'heading-sm',
  color: 'heading',
  wordBreak: 'break-word',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const resultCard = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  padding: 12,
  backgroundColor: 'layer-1',
  borderRadius: 'lg',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
});

function shortTypeName(dataType: string): string {
  const idx = dataType.lastIndexOf('.');
  return idx >= 0 ? dataType.slice(idx + 1) : dataType || 'JSON';
}

function isStringPortType(dataType: string): boolean {
  return dataType === 'System.String' || dataType === 'String' || dataType === 'string';
}

export function WorkflowExecutionPanel({
  workflow,
  descriptorsByType,
  savedState,
  onStateChange,
}: {
  workflow: WorkflowOverview;
  descriptorsByType: ReadonlyMap<string, WorkflowNodeDescriptor>;
  savedState?: WorkflowSessionState;
  onStateChange?: (next: WorkflowSessionState) => void;
}) {
  const { locale, t } = useHostI18n();
  const [boundaryDrafts, setBoundaryDrafts] = useState<Record<string, string>>(
    () => savedState?.boundaryDrafts ?? {},
  );
  const [executionResult, setExecutionResult] = useState<WorkflowExecuteResponse | null>(
    savedState?.result ?? null,
  );
  const [executionError, setExecutionError] = useState<string | null>(savedState?.error ?? null);

  const boundaryPortInfos = useMemo(() => {
    const nodesById = new Map(workflow.definition.nodes.map((node) => [node.id, node]));
    return workflow.definition.inputs.map((bp) => {
      const node = nodesById.get(bp.node);
      const descriptor = node ? descriptorsByType.get(node.type) : undefined;
      const portDesc = descriptor?.inputs.find((p) => p.port === bp.port);
      const dataType = portDesc?.dataType ?? '';
      return {
        key: `${bp.node}.${bp.port}`,
        node: bp.node,
        port: bp.port,
        dataType,
        isString: isStringPortType(dataType),
      };
    });
  }, [descriptorsByType, workflow]);

  const updateDraft = (key: string, value: string) => {
    const nextDrafts = { ...boundaryDrafts, [key]: value };
    setBoundaryDrafts(nextDrafts);
    onStateChange?.({
      boundaryDrafts: nextDrafts,
      result: executionResult,
      error: executionError,
    });
  };

  const executeMutation = useMutation({
    mutationFn: async () => {
      const inputs: WorkflowBoundaryInput[] = [];
      for (const info of boundaryPortInfos) {
        const raw = (boundaryDrafts[info.key] ?? '').trim();
        if (!raw) {
          continue;
        }
        if (info.isString) {
          inputs.push({ node: info.node, port: info.port, payloadsJson: [JSON.stringify(raw)] });
        } else {
          try {
            const parsed = JSON.parse(raw) as unknown;
            inputs.push({
              node: info.node,
              port: info.port,
              payloadsJson: [JSON.stringify(parsed)],
            });
          } catch {
            throw new Error(t('workflows.boundary.invalidJson', { port: info.key }));
          }
        }
      }
      return executeWorkflow(workflow.workflow, inputs);
    },
    onSuccess: (result) => {
      setExecutionResult(result);
      setExecutionError(null);
      onStateChange?.({ boundaryDrafts, result, error: null });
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
      onStateChange?.({ boundaryDrafts, result: executionResult, error: message });
      notifyHost({
        tone: 'negative',
        title: t('workflows.toast.executeFailedTitle'),
        description: message,
      });
    },
  });

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setExecutionError(null);
    executeMutation.mutate();
  };

  const unavailablePeerEntries = Object.entries(workflow.plan?.unavailablePeers ?? {});
  const workflowProblems = workflow.problems;

  return (
    <div className={panelStack}>
      <div className={panelStack}>
        <div className={titleGroup}>
          <Badge variant="informative" fillStyle="subtle">
            {t('globalSearch.category.workflow')}
          </Badge>
          <h3 className={workflowNameHeading}>{workflow.workflow}</h3>
        </div>

        <div className={titleGroup}>
          <StatusLight variant={workflow.executable ? 'positive' : 'negative'} size="S">
            {workflow.executable ? t('workflows.status.executable') : t('workflows.status.blocked')}
          </StatusLight>
          <Badge variant="neutral" fillStyle="subtle" size="S">
            {t('workflows.readOnlyBadge')}
          </Badge>
          <Badge variant="neutral" fillStyle="subtle" size="S">
            {t('workflows.bufferBadge', {
              capacity:
                workflow.definition.bufferCapacity > 0 ? workflow.definition.bufferCapacity : 16,
            })}
          </Badge>
          {workflow.definition.inputs.length > 0 ? (
            <Badge variant="informative" fillStyle="subtle" size="S">
              {t('workflows.boundaryInCount', { count: workflow.definition.inputs.length })}
            </Badge>
          ) : null}
          {workflow.definition.outputs.length > 0 ? (
            <Badge variant="informative" fillStyle="subtle" size="S">
              {t('workflows.boundaryOutCount', { count: workflow.definition.outputs.length })}
            </Badge>
          ) : null}
        </div>
      </div>

      {workflowProblems.length > 0 ? (
        <InlineAlert variant="negative">
          <Heading>{t('workflows.problemsHeading', { count: workflowProblems.length })}</Heading>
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

      {executionError ? (
        <InlineAlert variant="negative">
          <Heading>{t('workflows.output.failedHeading')}</Heading>
          <Content>{executionError}</Content>
        </InlineAlert>
      ) : null}

      <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
        <div className={panelStack}>
          {boundaryPortInfos.length === 0 ? (
            <Text styles={mutedText}>{t('developer.workflow.noBoundaryInputs')}</Text>
          ) : (
            boundaryPortInfos.map((info) => (
              <TextField
                key={info.key}
                label={`${info.key} (${shortTypeName(info.dataType)})`}
                value={boundaryDrafts[info.key] ?? ''}
                onChange={(value) => updateDraft(info.key, value)}
                placeholder={
                  info.isString
                    ? t('workflows.boundary.stringPlaceholder')
                    : t('workflows.boundary.jsonPlaceholder', {
                        type: shortTypeName(info.dataType),
                      })
                }
                styles={style({ width: 'full' })}
              />
            ))
          )}

          <div>
            <Button
              type="submit"
              variant="accent"
              isPending={executeMutation.isPending}
              isDisabled={!workflow.executable || executeMutation.isPending}
            >
              <Play />
              <Text>{t('developer.workflow.executeButton')}</Text>
            </Button>
          </div>
        </div>
      </Form>

      {executionResult ? (
        <div className={resultCard}>
          <div className={headerRow}>
            <StatusLight variant="positive">{t('workflows.output.title')}</StatusLight>
            <div className={titleGroup}>
              <Badge variant="positive" fillStyle="subtle" size="S">
                {t('workflows.output.outputsCount', { count: executionResult.outputs.length })}
              </Badge>
              <Badge variant="neutral" fillStyle="subtle" size="S">
                {t('workflows.output.progressCount', { count: executionResult.progress.length })}
              </Badge>
            </div>
          </div>

          <WorkflowOutputSections
            progress={executionResult.progress}
            outputs={executionResult.outputs}
            singleColumn
          />
        </div>
      ) : null}
    </div>
  );
}
