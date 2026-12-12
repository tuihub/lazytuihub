import {
  ActionButton,
  Badge,
  Button,
  Content,
  Dialog,
  DialogContainer,
  Divider,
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
import Keyboard from '@react-spectrum/s2/icons/Keyboard';
import Play from '@react-spectrum/s2/icons/Play';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery } from '@tanstack/react-query';
import { type FormEvent, useMemo, useState } from 'react';
import { ApiError, hostFetchJson } from '../services/apiClient';
import { formatShortcutLabel } from '../services/shortcuts';
import { notifyHost, useShellStore } from '../state/shellStore';
import type {
  CapabilitiesResponse,
  CapabilityAction,
  CapabilityExecuteResponse,
  CapabilityParameter,
} from '../types/api';

interface SelectedAction {
  group: string;
  action: CapabilityAction;
}

const pageContainer = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 20,
  padding: 24,
  maxWidth: '[1200px]',
  width: 'full',
  marginX: 'auto',
  boxSizing: 'border-box',
});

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

const workbenchGrid = style({
  display: 'grid',
  gridTemplateColumns: 'minmax(260px, 340px) minmax(0, 1fr)',
  gap: 16,
  minHeight: '[460px]',
});

const panelCard = style({
  backgroundColor: 'base',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'xl',
  padding: 16,
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  minHeight: 0,
  boxSizing: 'border-box',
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
      initial[param.name] = Boolean(param.defaultValue);
    } else if (param.defaultValue !== null && param.defaultValue !== undefined) {
      initial[param.name] = String(param.defaultValue);
    } else if (
      param.kind === 'enum' &&
      !param.optional &&
      param.choices &&
      param.choices.length > 0
    ) {
      initial[param.name] = param.choices[0];
    } else {
      initial[param.name] = '';
    }
  }
  return initial;
}

function ActionExecutionForm({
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
  const [lastResult, setLastResult] = useState<CapabilityExecuteResponse | null>(null);

  const executeMutation = useMutation({
    mutationFn: async () => {
      const args: Record<string, unknown> = {};
      const secrets: Record<string, string> = {};

      for (const param of selected.action.parameters) {
        const raw = values[param.name];
        if (param.kind === 'secret') {
          const text = typeof raw === 'string' ? raw : '';
          if (!param.optional && text.length === 0) {
            throw new Error(`Secret parameter '${param.name}' is required.`);
          }
          if (text.length > 0) {
            secrets[param.name] = text;
          }
          continue;
        }
        if (param.kind === 'boolean') {
          args[param.name] = Boolean(raw);
          continue;
        }
        const text = typeof raw === 'string' ? raw.trim() : '';
        if (text.length === 0) {
          if (!param.optional) {
            throw new Error(`Parameter '${param.name}' is required.`);
          }
          continue;
        }
        if (param.kind === 'number') {
          const numeric = Number(text);
          if (!Number.isFinite(numeric)) {
            throw new Error(`Parameter '${param.name}' must be a valid number.`);
          }
          args[param.name] = numeric;
        } else {
          args[param.name] = text;
        }
      }

      return hostFetchJson<CapabilityExecuteResponse>(
        `/api/web/capabilities/${encodeURIComponent(selected.group)}/${encodeURIComponent(selected.action.name)}`,
        {
          method: 'POST',
          body: JSON.stringify({ arguments: args, secrets }),
        },
      );
    },
    onSuccess: (response) => {
      setValidationError(null);
      setLastResult(response);
      notifyHost({
        tone: response.ok ? 'positive' : 'negative',
        title: `${selected.group}.${selected.action.name}`,
        description: response.ok
          ? 'Operation completed.'
          : 'Operation reported an unsuccessful result.',
      });
    },
    onError: (error) => {
      const message =
        error instanceof ApiError
          ? error.message
          : error instanceof Error
            ? error.message
            : 'Operation failed.';
      setValidationError(message);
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
              <h3 className={actionNameHeading}>{selected.action.name}</h3>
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
              const val = values[param.name];
              if (param.kind === 'boolean') {
                return (
                  <Switch
                    key={param.name}
                    isSelected={Boolean(val)}
                    onChange={(checked) =>
                      setValues((prev) => ({ ...prev, [param.name]: checked }))
                    }
                  >
                    {param.name}
                    {param.optional ? ' (optional)' : ''}
                  </Switch>
                );
              }
              if (param.kind === 'enum') {
                const choices = param.choices ?? [];
                return (
                  <Picker
                    key={param.name}
                    label={param.name}
                    isRequired={!param.optional}
                    placeholder={param.optional ? 'Optional (default)' : 'Select value'}
                    selectedKey={typeof val === 'string' && val.length > 0 ? val : null}
                    onSelectionChange={(key) =>
                      setValues((prev) => ({
                        ...prev,
                        [param.name]: typeof key === 'string' ? key : '',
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
                    key={param.name}
                    label={param.name}
                    type="password"
                    isRequired={!param.optional}
                    value={typeof val === 'string' ? val : ''}
                    onChange={(next) => setValues((prev) => ({ ...prev, [param.name]: next }))}
                    description="Sent securely as a secret value."
                    styles={style({ width: 'full' })}
                  />
                );
              }
              return (
                <TextField
                  key={param.name}
                  label={param.name}
                  inputMode={param.kind === 'number' ? 'decimal' : undefined}
                  isRequired={!param.optional}
                  value={typeof val === 'string' ? val : ''}
                  onChange={(next) => setValues((prev) => ({ ...prev, [param.name]: next }))}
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

function useCapabilitiesQuery(enabled = true) {
  return useQuery({
    queryKey: ['host-capabilities'],
    queryFn: () => hostFetchJson<CapabilitiesResponse>('/api/web/capabilities'),
    enabled,
    retry: false,
  });
}

function filterGroups(data: CapabilitiesResponse | undefined, search: string) {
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
          group.name.toLowerCase().includes(q) ||
          action.name.toLowerCase().includes(q) ||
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
              key={`${selected.group}:${selected.action.name}`}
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
                  <Content>
                    {query.error instanceof Error ? query.error.message : 'Request failed.'}
                  </Content>
                </InlineAlert>
              ) : filtered.length === 0 ? (
                <div className={centerState}>
                  <Text>No matching operations found.</Text>
                </div>
              ) : (
                <div className={listScroll}>
                  {filtered.map((group) => (
                    <div key={group.name} className="lth-cap-group">
                      <div className="lth-cap-group-title">{group.name}</div>
                      {group.actions.map((action) => (
                        <button
                          key={`${group.name}:${action.name}`}
                          type="button"
                          className="lth-cap-item"
                          onClick={() => setSelected({ group: group.name, action })}
                        >
                          <div className="lth-cap-item-main">
                            <span className="lth-cap-item-name">{action.name}</span>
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

export function OperationsView() {
  const [search, setSearch] = useState('');
  const [selectedKey, setSelectedKey] = useState<string | null>(null);
  const query = useCapabilitiesQuery(true);
  const filtered = useMemo(() => filterGroups(query.data, search), [query.data, search]);

  const selected: SelectedAction | null = useMemo(() => {
    for (const group of filtered) {
      for (const action of group.actions) {
        const key = `${group.name}:${action.name}`;
        if (key === selectedKey) {
          return { group: group.name, action };
        }
      }
    }
    const firstGroup = filtered[0];
    if (firstGroup && firstGroup.actions.length > 0) {
      return { group: firstGroup.name, action: firstGroup.actions[0] };
    }
    return null;
  }, [filtered, selectedKey]);

  return (
    <div className="lth-scroll-page">
      <div className={pageContainer}>
        <header className={headerRow}>
          <div className={titleGroup}>
            <Keyboard />
            <div>
              <Heading level={1} styles={style({ margin: 0, font: 'heading-lg' })}>
                Operations
              </Heading>
              <Text styles={mutedText}>
                Discover and invoke typed plugin and host capabilities directly, or press{' '}
                <kbd className="lth-kbd">{formatShortcutLabel('Mod+K')}</kbd> from anywhere.
              </Text>
            </div>
          </div>

          <ActionButton onPress={() => void query.refetch()} isDisabled={query.isFetching}>
            <Refresh />
            <Text>Refresh</Text>
          </ActionButton>
        </header>

        {query.isLoading ? (
          <div className={centerState}>
            <ProgressCircle aria-label="Loading capabilities" isIndeterminate />
            <Text>Loading capabilities...</Text>
          </div>
        ) : query.isError ? (
          <InlineAlert variant="negative">
            <Heading>Unable to load capabilities</Heading>
            <Content>
              {query.error instanceof Error ? query.error.message : 'Capability catalog failed.'}
            </Content>
          </InlineAlert>
        ) : (
          <div className={workbenchGrid}>
            <section className={panelCard} aria-label="Operation catalog">
              <SearchField
                aria-label="Search capabilities"
                placeholder="Search operations..."
                value={search}
                onChange={setSearch}
                styles={style({ width: 'full' })}
              />
              <Divider />
              <div className={listScroll}>
                {filtered.length === 0 ? (
                  <Text styles={mutedText}>No matching capabilities.</Text>
                ) : (
                  filtered.map((group) => (
                    <div key={group.name} className="lth-cap-group">
                      <div className="lth-cap-group-title">{group.name}</div>
                      {group.actions.map((action) => {
                        const key = `${group.name}:${action.name}`;
                        const active =
                          selected?.group === group.name && selected.action.name === action.name;
                        return (
                          <button
                            key={key}
                            type="button"
                            className={`lth-cap-item${active ? ' is-active' : ''}`}
                            onClick={() => setSelectedKey(key)}
                          >
                            <div className="lth-cap-item-main">
                              <span className="lth-cap-item-name">{action.name}</span>
                              {action.description ? (
                                <span className="lth-cap-item-desc">{action.description}</span>
                              ) : null}
                            </div>
                          </button>
                        );
                      })}
                    </div>
                  ))
                )}
              </div>
            </section>

            <section className={panelCard} aria-label="Operation parameters and output">
              {selected ? (
                <ActionExecutionForm
                  key={`${selected.group}:${selected.action.name}`}
                  selected={selected}
                />
              ) : (
                <div className={centerState}>
                  <Text styles={mutedText}>
                    Select an operation from the list to inspect and run it.
                  </Text>
                </div>
              )}
            </section>
          </div>
        )}
      </div>
    </div>
  );
}
