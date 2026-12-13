import {
  Badge,
  Button,
  Content,
  Form,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  StatusLight,
  Switch,
  Text,
  TextField,
} from '@react-spectrum/s2';
import Play from '@react-spectrum/s2/icons/Play';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery } from '@tanstack/react-query';
import { type FormEvent, useEffect, useRef, useState } from 'react';
import { useHostI18n } from '../i18n';
import { formatHostError } from '../services/apiClient';
import { inspectCapabilities, invokeCapability } from '../services/controlApi';
import { notifyHost } from '../state/shellStore';
import type {
  CapabilitiesResponse,
  CapabilityAction,
  CapabilityInvokeResponse,
  CapabilityParameter,
} from '../types/api';

export interface SelectedAction {
  group: string;
  action: CapabilityAction;
}

export interface OperationSessionState {
  values: Record<string, string | boolean>;
  result: CapabilityInvokeResponse | null;
  error: string | null;
}

const headerRow = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 8,
  flexWrap: 'wrap',
});

const titleGroup = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const formStack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  width: 'full',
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

const actionNameHeading = style({
  margin: 0,
  font: 'heading-sm',
  color: 'heading',
});

const outputSectionHeading = style({
  margin: 0,
  marginBottom: 4,
  font: 'heading-2xs',
  color: 'heading',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

function buildInitialValues(
  parameters: readonly CapabilityParameter[],
): Record<string, string | boolean> {
  const initial: Record<string, string | boolean> = {};
  for (const param of parameters) {
    if (param.kind === 'boolean') {
      initial[param.parameter] = Boolean(param.defaultValue);
    } else if (param.defaultValue !== null && param.defaultValue !== undefined) {
      initial[param.parameter] = String(param.defaultValue);
    } else if (param.kind === 'enum' && !param.optional && param.choices.length > 0) {
      initial[param.parameter] = param.choices[0];
    } else {
      initial[param.parameter] = '';
    }
  }
  return initial;
}

export function ActionExecutionForm({
  selected,
  savedState,
  onStateChange,
}: {
  selected: SelectedAction;
  savedState?: OperationSessionState;
  onStateChange?: (next: OperationSessionState) => void;
}) {
  const { locale, t } = useHostI18n();
  const [values, setValues] = useState<Record<string, string | boolean>>(
    () => savedState?.values ?? buildInitialValues(selected.action.parameters),
  );
  const [validationError, setValidationError] = useState<string | null>(savedState?.error ?? null);
  const [lastResult, setLastResult] = useState<CapabilityInvokeResponse | null>(
    savedState?.result ?? null,
  );
  const [cancelledNotice, setCancelledNotice] = useState<string | null>(null);
  const abortControllerRef = useRef<AbortController | null>(null);

  useEffect(() => {
    return () => {
      abortControllerRef.current?.abort();
      abortControllerRef.current = null;
    };
  }, []);

  const commitValues = (nextValues: Record<string, string | boolean>) => {
    setValues(nextValues);
    onStateChange?.({ values: nextValues, result: lastResult, error: validationError });
  };

  const executeMutation = useMutation({
    mutationFn: async () => {
      const argumentsJson: Record<string, string> = {};
      const secrets: Record<string, string> = {};

      for (const param of selected.action.parameters) {
        const raw = values[param.parameter];
        if (param.kind === 'secret') {
          const text = typeof raw === 'string' ? raw : '';
          if (!param.optional && text.length === 0) {
            throw new Error(t('operations.runner.secretRequired', { name: param.parameter }));
          }
          if (text.length > 0) {
            secrets[param.parameter] = text;
          }
          continue;
        }
        if (param.kind === 'boolean') {
          argumentsJson[param.parameter] = JSON.stringify(Boolean(raw));
          continue;
        }
        const text = typeof raw === 'string' ? raw.trim() : '';
        if (text.length === 0) {
          if (!param.optional) {
            throw new Error(t('operations.runner.paramRequired', { name: param.parameter }));
          }
          continue;
        }
        if (param.kind === 'number') {
          const numeric = Number(text);
          if (!Number.isFinite(numeric)) {
            throw new Error(t('operations.runner.paramNumber', { name: param.parameter }));
          }
          argumentsJson[param.parameter] = JSON.stringify(numeric);
        } else {
          argumentsJson[param.parameter] = JSON.stringify(text);
        }
      }

      abortControllerRef.current?.abort();
      const controller = new AbortController();
      abortControllerRef.current = controller;
      try {
        return await invokeCapability(
          {
            group: selected.group,
            action: selected.action.action,
            argumentsJson,
            secrets,
          },
          controller.signal,
        );
      } finally {
        if (abortControllerRef.current === controller) {
          abortControllerRef.current = null;
        }
      }
    },
    onSuccess: (response) => {
      setValidationError(null);
      setCancelledNotice(null);
      setLastResult(response);
      onStateChange?.({ values, result: response, error: null });
      notifyHost({
        tone: response.ok ? 'positive' : 'negative',
        title: `${selected.group}.${selected.action.action}`,
        description: response.ok
          ? t('operations.runner.toastSuccessDesc')
          : t('operations.runner.toastUnsuccessfulDesc'),
      });
    },
    onError: (error) => {
      if (error instanceof DOMException && error.name === 'AbortError') {
        const notice = t('operations.runner.cancelledNotice');
        setValidationError(null);
        setCancelledNotice(notice);
        notifyHost({
          tone: 'info',
          title: `${selected.group}.${selected.action.action}`,
          description: notice,
        });
        return;
      }
      setCancelledNotice(null);
      const message = formatHostError(error, t, t('operations.runner.failedFallback'), locale);
      setValidationError(message);
      onStateChange?.({ values, result: lastResult, error: message });
    },
  });

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setValidationError(null);
    setCancelledNotice(null);
    executeMutation.mutate();
  };

  return (
    <div className={formStack}>
      <div className={formStack}>
        <div className={titleGroup}>
          <Badge variant="neutral" fillStyle="subtle">
            {selected.group}
          </Badge>
          <h3 className={actionNameHeading}>{selected.action.action}</h3>
        </div>
        {selected.action.description ? (
          <Text styles={mutedText}>{selected.action.description}</Text>
        ) : null}
      </div>

      {selected.action.dataLossNotice ? (
        <InlineAlert variant="notice">
          <Heading>{t('operations.runner.dataLossHeading')}</Heading>
          <Content>{selected.action.dataLossNotice}</Content>
        </InlineAlert>
      ) : null}

      {validationError ? (
        <InlineAlert variant="negative">
          <Heading>{t('operations.runner.executionErrorHeading')}</Heading>
          <Content>{validationError}</Content>
        </InlineAlert>
      ) : cancelledNotice ? (
        <InlineAlert variant="informative">
          <Content>{cancelledNotice}</Content>
        </InlineAlert>
      ) : null}

      <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
        <div className={formStack}>
          {selected.action.parameters.length === 0 ? (
            <Text styles={mutedText}>{t('operations.runner.noParams')}</Text>
          ) : (
            selected.action.parameters.map((param) => {
              const val = values[param.parameter];
              if (param.kind === 'boolean') {
                return (
                  <Switch
                    key={param.parameter}
                    isSelected={Boolean(val)}
                    onChange={(checked) => commitValues({ ...values, [param.parameter]: checked })}
                  >
                    {param.optional
                      ? t('operations.runner.optionalSuffix', { name: param.parameter })
                      : param.parameter}
                  </Switch>
                );
              }
              if (param.kind === 'enum') {
                const choices = param.choices;
                return (
                  <Picker
                    key={param.parameter}
                    label={param.parameter}
                    isRequired={!param.optional}
                    placeholder={
                      param.optional
                        ? t('operations.runner.enumOptionalPlaceholder')
                        : t('operations.runner.enumSelectPlaceholder')
                    }
                    selectedKey={typeof val === 'string' && val.length > 0 ? val : null}
                    onSelectionChange={(key) =>
                      commitValues({
                        ...values,
                        [param.parameter]: typeof key === 'string' ? key : '',
                      })
                    }
                    styles={style({ width: 'full' })}
                  >
                    {choices.map((choice) => (
                      <PickerItem key={choice} id={choice} textValue={choice}>
                        {choice}
                      </PickerItem>
                    ))}
                  </Picker>
                );
              }
              if (param.kind === 'secret') {
                return (
                  <TextField
                    key={param.parameter}
                    label={param.parameter}
                    type="password"
                    isRequired={!param.optional}
                    value={typeof val === 'string' ? val : ''}
                    onChange={(next) => commitValues({ ...values, [param.parameter]: next })}
                    description={t('operations.runner.secretDesc')}
                    styles={style({ width: 'full' })}
                  />
                );
              }
              return (
                <TextField
                  key={param.parameter}
                  label={param.parameter}
                  inputMode={param.kind === 'number' ? 'decimal' : undefined}
                  isRequired={!param.optional}
                  value={typeof val === 'string' ? val : ''}
                  onChange={(next) => commitValues({ ...values, [param.parameter]: next })}
                  placeholder={
                    param.defaultValue !== null && param.defaultValue !== undefined
                      ? t('operations.runner.defaultPlaceholder', {
                          value: String(param.defaultValue),
                        })
                      : param.valueType
                  }
                  styles={style({ width: 'full' })}
                />
              );
            })
          )}

          <div className={titleGroup}>
            <Button
              type="submit"
              variant={selected.action.dataLossNotice ? 'negative' : 'accent'}
              isPending={executeMutation.isPending}
              isDisabled={executeMutation.isPending}
            >
              <Play />
              <Text>{t('operations.runner.runButton')}</Text>
            </Button>
            {executeMutation.isPending ? (
              <Button variant="secondary" onPress={() => abortControllerRef.current?.abort()}>
                {t('common.cancel')}
              </Button>
            ) : null}
          </div>
        </div>
      </Form>

      {lastResult ? (
        <div className={resultCard}>
          <div className={headerRow}>
            <StatusLight variant={lastResult.ok ? 'positive' : 'negative'}>
              {lastResult.ok ? t('operations.runner.succeeded') : t('operations.runner.failed')}
            </StatusLight>
            <div className={titleGroup}>
              <Badge variant="neutral" fillStyle="subtle" size="S">
                {t('operations.runner.outputsCount', { count: lastResult.outputs.length })}
              </Badge>
              {lastResult.workflowTraces.length > 0 ? (
                <Badge variant="informative" fillStyle="subtle" size="S">
                  {t('developer.trace.count', { count: lastResult.workflowTraces.length })}
                </Badge>
              ) : (
                <Badge variant="neutral" fillStyle="subtle" size="S">
                  {t('developer.trace.localOnlyBadge')}
                </Badge>
              )}
              {lastResult.notifications.length > 0 ? (
                <Badge variant="informative" fillStyle="subtle" size="S">
                  {t('operations.runner.noticesCount', { count: lastResult.notifications.length })}
                </Badge>
              ) : null}
            </div>
          </div>

          {lastResult.notifications.length > 0 ? (
            <InlineAlert variant="informative">
              <Heading>{t('operations.runner.notificationsHeading')}</Heading>
              <Content>
                <ul className="lth-compact-list">
                  {lastResult.notifications.map((note) => (
                    <li key={note}>{note}</li>
                  ))}
                </ul>
              </Content>
            </InlineAlert>
          ) : null}

          {lastResult.result !== null && lastResult.result !== undefined ? (
            <div>
              <h4 className={outputSectionHeading}>{t('operations.runner.resultHeading')}</h4>
              <pre className="lth-json-pre lth-json-pre-tall">
                {JSON.stringify(lastResult.result, null, 2)}
              </pre>
            </div>
          ) : null}

          {lastResult.outputs.length > 0 ? (
            <div>
              <h4 className={outputSectionHeading}>{t('operations.runner.outputsHeading')}</h4>
              <pre className="lth-json-pre lth-json-pre-tall">
                {JSON.stringify(lastResult.outputs, null, 2)}
              </pre>
            </div>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}

export function useCapabilitiesQuery(enabled = true) {
  return useQuery({
    queryKey: ['host-capabilities'],
    queryFn: inspectCapabilities,
    enabled,
    retry: false,
  });
}

export function filterGroups(data: CapabilitiesResponse | undefined, search: string) {
  const groups = data?.groups ?? [];
  const q = search.trim().toLowerCase();
  if (!q) {
    return groups;
  }
  return groups
    .map((group) => ({
      ...group,
      actions: group.actions.filter(
        (action) =>
          group.group.toLowerCase().includes(q) ||
          action.action.toLowerCase().includes(q) ||
          action.description.toLowerCase().includes(q),
      ),
    }))
    .filter((group) => group.actions.length > 0);
}
