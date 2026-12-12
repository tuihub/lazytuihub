import {
  ActionButton,
  Badge,
  Button,
  Content,
  Dialog,
  DialogContainer,
  Form,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  ProgressCircle,
  SearchField,
  StatusLight,
  Switch,
  Text,
  TextField,
} from '@react-spectrum/s2';
import ChevronLeft from '@react-spectrum/s2/icons/ChevronLeft';
import Play from '@react-spectrum/s2/icons/Play';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery } from '@tanstack/react-query';
import { type FormEvent, useMemo, useState } from 'react';
import { formatErrorMessage } from '../services/apiClient';
import { inspectCapabilities, invokeCapability } from '../services/controlApi';
import { notifyHost, useShellStore } from '../state/shellStore';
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

const headerRow = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 12,
  flexWrap: 'wrap',
});

const titleGroup = style({
  display: 'flex',
  alignItems: 'center',
  gap: 12,
});

const paletteBody = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  minHeight: '[420px]',
});

const listScroll = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  overflowY: 'auto',
  maxHeight: '[380px]',
  paddingEnd: 4,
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
  padding: 16,
  backgroundColor: 'layer-1',
  borderRadius: 'lg',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
});

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 32,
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
  onBack,
}: {
  selected: SelectedAction;
  onBack?: () => void;
}) {
  const [values, setValues] = useState<Record<string, string | boolean>>(() =>
    buildInitialValues(selected.action.parameters),
  );
  const [validationError, setValidationError] = useState<string | null>(null);
  const [lastResult, setLastResult] = useState<CapabilityInvokeResponse | null>(null);

  const executeMutation = useMutation({
    mutationFn: async () => {
      const argumentsJson: Record<string, string> = {};
      const secrets: Record<string, string> = {};

      for (const param of selected.action.parameters) {
        const raw = values[param.parameter];
        if (param.kind === 'secret') {
          const text = typeof raw === 'string' ? raw : '';
          if (!param.optional && text.length === 0) {
            throw new Error(`Secret parameter '${param.parameter}' is required.`);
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
            throw new Error(`Parameter '${param.parameter}' is required.`);
          }
          continue;
        }
        if (param.kind === 'number') {
          const numeric = Number(text);
          if (!Number.isFinite(numeric)) {
            throw new Error(`Parameter '${param.parameter}' must be a valid number.`);
          }
          argumentsJson[param.parameter] = JSON.stringify(numeric);
        } else {
          argumentsJson[param.parameter] = JSON.stringify(text);
        }
      }

      return invokeCapability({
        group: selected.group,
        action: selected.action.action,
        argumentsJson,
        secrets,
      });
    },
    onSuccess: (response) => {
      setValidationError(null);
      setLastResult(response);
      notifyHost({
        tone: response.ok ? 'positive' : 'negative',
        title: `${selected.group}.${selected.action.action}`,
        description: response.ok
          ? 'Operation completed.'
          : 'Operation reported an unsuccessful result.',
      });
    },
    onError: (error) => {
      setValidationError(formatErrorMessage(error, 'Operation failed.'));
    },
  });

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setValidationError(null);
    executeMutation.mutate();
  };

  return (
    <div className={formStack}>
      <div className={headerRow}>
        <div className={titleGroup}>
          {onBack ? (
            <ActionButton isQuiet size="S" onPress={onBack} aria-label="Back to command list">
              <ChevronLeft />
            </ActionButton>
          ) : null}
          <div>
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
        </div>
      </div>

      {selected.action.dataLossNotice ? (
        <InlineAlert variant="notice">
          <Heading>Caution: Potential Data Loss</Heading>
          <Content>{selected.action.dataLossNotice}</Content>
        </InlineAlert>
      ) : null}

      {validationError ? (
        <InlineAlert variant="negative">
          <Heading>Execution error</Heading>
          <Content>{validationError}</Content>
        </InlineAlert>
      ) : null}

      <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
        <div className={formStack}>
          {selected.action.parameters.length === 0 ? (
            <Text styles={mutedText}>This operation takes no input parameters.</Text>
          ) : (
            selected.action.parameters.map((param) => {
              const val = values[param.parameter];
              if (param.kind === 'boolean') {
                return (
                  <Switch
                    key={param.parameter}
                    isSelected={Boolean(val)}
                    onChange={(checked) =>
                      setValues((prev) => ({ ...prev, [param.parameter]: checked }))
                    }
                  >
                    {param.parameter}
                    {param.optional ? ' (optional)' : ''}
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
                    placeholder={param.optional ? 'Optional (default)' : 'Select value'}
                    selectedKey={typeof val === 'string' && val.length > 0 ? val : null}
                    onSelectionChange={(key) =>
                      setValues((prev) => ({
                        ...prev,
                        [param.parameter]: typeof key === 'string' ? key : '',
                      }))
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
                    onChange={(next) => setValues((prev) => ({ ...prev, [param.parameter]: next }))}
                    description="Sent securely as a secret value."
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
                  onChange={(next) => setValues((prev) => ({ ...prev, [param.parameter]: next }))}
                  placeholder={
                    param.defaultValue !== null && param.defaultValue !== undefined
                      ? `Default: ${String(param.defaultValue)}`
                      : param.valueType
                  }
                  styles={style({ width: 'full' })}
                />
              );
            })
          )}

          <div>
            <Button
              type="submit"
              variant={selected.action.dataLossNotice ? 'negative' : 'accent'}
              isPending={executeMutation.isPending}
              isDisabled={executeMutation.isPending}
            >
              <Play />
              <Text>Run Operation</Text>
            </Button>
          </div>
        </div>
      </Form>

      {lastResult ? (
        <div className={resultCard}>
          <div className={headerRow}>
            <StatusLight variant={lastResult.ok ? 'positive' : 'negative'}>
              {lastResult.ok ? 'Succeeded' : 'Failed'}
            </StatusLight>
            <div className={titleGroup}>
              <Badge variant="neutral" fillStyle="subtle">
                {lastResult.outputs.length} output(s)
              </Badge>
              {lastResult.notifications.length > 0 ? (
                <Badge variant="informative" fillStyle="subtle">
                  {lastResult.notifications.length} notice(s)
                </Badge>
              ) : null}
            </div>
          </div>

          {lastResult.notifications.length > 0 ? (
            <InlineAlert variant="informative">
              <Heading>Notifications</Heading>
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
              <h4 className={outputSectionHeading}>Result</h4>
              <pre className="lth-json-pre">{JSON.stringify(lastResult.result, null, 2)}</pre>
            </div>
          ) : null}

          {lastResult.outputs.length > 0 ? (
            <div>
              <h4 className={outputSectionHeading}>Outputs</h4>
              <pre className="lth-json-pre">{JSON.stringify(lastResult.outputs, null, 2)}</pre>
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

function PaletteDialogContent() {
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<SelectedAction | null>(null);
  const query = useCapabilitiesQuery(true);
  const filtered = useMemo(() => filterGroups(query.data, search), [query.data, search]);

  return (
    <Dialog size="L" isDismissible data-react-aria-top-layer="true">
      <Heading slot="title">Operations Palette</Heading>
      <Content>
        <div className={paletteBody}>
          {selected ? (
            <ActionExecutionForm
              key={`${selected.group}:${selected.action.action}`}
              selected={selected}
              onBack={() => setSelected(null)}
            />
          ) : (
            <>
              <SearchField
                aria-label="Search operations"
                placeholder="Filter capabilities by group, action, or description..."
                value={search}
                onChange={setSearch}
                autoFocus
                styles={style({ width: 'full' })}
              />

              {query.isLoading ? (
                <div className={centerState}>
                  <ProgressCircle aria-label="Loading operations" isIndeterminate />
                  <Text>Loading capability catalog...</Text>
                </div>
              ) : query.isError ? (
                <InlineAlert variant="negative">
                  <Heading>Unable to load capabilities</Heading>
                  <Content>{formatErrorMessage(query.error, 'Request failed.')}</Content>
                </InlineAlert>
              ) : filtered.length === 0 ? (
                <div className={centerState}>
                  <Text>No matching operations found.</Text>
                </div>
              ) : (
                <div className={listScroll}>
                  {filtered.map((group) => (
                    <div key={group.group} className="lth-cap-group">
                      <div className="lth-cap-group-title">{group.group}</div>
                      {group.actions.map((action) => (
                        <button
                          key={`${group.group}:${action.action}`}
                          type="button"
                          className="lth-cap-item"
                          onClick={() => setSelected({ group: group.group, action })}
                        >
                          <div className="lth-cap-item-main">
                            <span className="lth-cap-item-name">{action.action}</span>
                            {action.description ? (
                              <span className="lth-cap-item-desc">{action.description}</span>
                            ) : null}
                          </div>
                          <div className="lth-cap-item-badges">
                            {action.dataLossNotice ? (
                              <Badge variant="notice" fillStyle="subtle" size="S">
                                Caution
                              </Badge>
                            ) : null}
                            <Badge variant="neutral" fillStyle="subtle" size="S">
                              {action.parameters.length} param
                              {action.parameters.length === 1 ? '' : 's'}
                            </Badge>
                          </div>
                        </button>
                      ))}
                    </div>
                  ))}
                </div>
              )}
            </>
          )}
        </div>
      </Content>
    </Dialog>
  );
}

export function OperationsPalette() {
  const paletteOpen = useShellStore((state) => state.paletteOpen);
  const setPaletteOpen = useShellStore((state) => state.setPaletteOpen);

  return (
    <DialogContainer onDismiss={() => setPaletteOpen(false)}>
      {paletteOpen ? <PaletteDialogContent /> : null}
    </DialogContainer>
  );
}
