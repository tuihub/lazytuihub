import {
  ActionButton,
  AlertDialog,
  Badge,
  Button,
  Content,
  DialogContainer,
  Divider,
  Heading,
  InlineAlert,
  ProgressCircle,
  StatusLight,
  Switch,
  Text,
  TextArea,
} from '@react-spectrum/s2';
import ChevronDown from '@react-spectrum/s2/icons/ChevronDown';
import ChevronRight from '@react-spectrum/s2/icons/ChevronRight';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { ApiError, hostFetchJson } from '../../services/apiClient';
import { notifyHost, useShellStore } from '../../state/shellStore';
import type { PluginsResponse, PluginTaskView, PluginView } from '../../types/api';

const stack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

const rowBetween = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 12,
  flexWrap: 'wrap',
});

const inlineCluster = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const pluginCard = style({
  backgroundColor: 'base',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'xl',
  padding: 16,
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const monoText = style({
  font: 'code-xs',
  color: 'neutral-subdued',
});

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  padding: 36,
});

function activationVariant(activation: string): 'positive' | 'notice' | 'negative' | 'neutral' {
  const lower = activation.toLowerCase();
  if (lower === 'active') {
    return 'positive';
  }
  if (lower === 'maintenance') {
    return 'notice';
  }
  if (lower === 'disabled' || lower === 'inactive') {
    return 'neutral';
  }
  return 'negative';
}

function PluginRowCard({
  plugin,
  tasks,
  onToggleEnabled,
  onSaveSettings,
  onRequestHook,
  busy,
}: {
  plugin: PluginView;
  tasks: PluginTaskView[];
  onToggleEnabled: (id: string, enabled: boolean) => void;
  onSaveSettings: (id: string, parsedSettings: Record<string, unknown>) => Promise<void>;
  onRequestHook: (id: string, name: string, hook: 'cleanup' | 'uninstall') => void;
  busy: boolean;
}) {
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [settingsText, setSettingsText] = useState(() =>
    JSON.stringify(plugin.saved.settings ?? {}, null, 2),
  );
  const [settingsError, setSettingsError] = useState<string | null>(null);
  const [savingSettings, setSavingSettings] = useState(false);

  const spec = plugin.saved.spec;
  const declaration = plugin.saved.declaration;
  const canInvokeHooks =
    plugin.activation.toLowerCase() === 'active' ||
    plugin.activation.toLowerCase() === 'maintenance';

  const handleSave = async () => {
    try {
      const parsed: unknown = JSON.parse(settingsText);
      if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
        setSettingsError('Plugin settings must be a JSON object.');
        return;
      }
      setSettingsError(null);
      setSavingSettings(true);
      await onSaveSettings(spec.id, parsed as Record<string, unknown>);
    } catch (error) {
      setSettingsError(error instanceof Error ? error.message : 'Invalid JSON.');
    } finally {
      setSavingSettings(false);
    }
  };

  return (
    <article className={pluginCard}>
      <div className={rowBetween}>
        <div>
          <div className={inlineCluster}>
            <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
              {spec.name}
            </Heading>
            {spec.version ? (
              <Badge variant="neutral" fillStyle="subtle" size="S">
                v{spec.version}
              </Badge>
            ) : null}
            {spec.required ? (
              <Badge variant="informative" fillStyle="subtle" size="S">
                Required
              </Badge>
            ) : null}
            <Badge variant="neutral" fillStyle="outline" size="S">
              {plugin.availability}
            </Badge>
          </div>
          <div className={monoText}>{spec.id}</div>
        </div>

        <div className={inlineCluster}>
          <StatusLight variant={activationVariant(plugin.activation)}>
            {plugin.activation}
          </StatusLight>
          <Switch
            isSelected={plugin.saved.enabled}
            isDisabled={busy || spec.required}
            onChange={(next) => onToggleEnabled(spec.id, next)}
          >
            Enabled
          </Switch>
        </div>
      </div>

      {plugin.reason ? (
        <InlineAlert variant="notice">
          <Heading>Status diagnostic</Heading>
          <Content>{plugin.reason}</Content>
        </InlineAlert>
      ) : null}

      <div className={inlineCluster}>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {declaration.nodes.length} node(s)
        </Badge>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {declaration.commands.length} command group(s)
        </Badge>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {declaration.pages?.length ?? 0} page(s)
        </Badge>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {tasks.length} task(s)
        </Badge>
      </div>

      {tasks.length > 0 ? (
        <div className="lth-task-list">
          {tasks.map((task) => (
            <div key={`${task.pluginId}:${task.declaration.id}`} className="lth-task-row">
              <code>{task.declaration.id}</code>
              <StatusLight
                size="S"
                variant={
                  task.state.toLowerCase() === 'ready' || task.state.toLowerCase() === 'active'
                    ? 'positive'
                    : 'notice'
                }
              >
                {task.state}
              </StatusLight>
              {task.reason ? <span className="lth-muted-inline">{task.reason}</span> : null}
            </div>
          ))}
        </div>
      ) : null}

      <Divider />

      <div className={rowBetween}>
        <ActionButton isQuiet size="S" onPress={() => setSettingsOpen((open) => !open)}>
          {settingsOpen ? <ChevronDown /> : <ChevronRight />}
          <Text>Settings JSON</Text>
        </ActionButton>

        <div className={inlineCluster}>
          {declaration.hasCleanup ? (
            <Button
              size="S"
              variant="secondary"
              isDisabled={!canInvokeHooks || busy}
              onPress={() => onRequestHook(spec.id, spec.name, 'cleanup')}
            >
              Run Cleanup Hook
            </Button>
          ) : null}
          {declaration.hasUninstall ? (
            <Button
              size="S"
              variant="negative"
              fillStyle="outline"
              isDisabled={!canInvokeHooks || busy}
              onPress={() => onRequestHook(spec.id, spec.name, 'uninstall')}
            >
              Run Uninstall Hook
            </Button>
          ) : null}
        </div>
      </div>

      {settingsOpen ? (
        <div className={stack}>
          <TextArea
            label={`JSON settings for ${spec.name}`}
            value={settingsText}
            onChange={(next) => {
              setSettingsText(next);
              setSettingsError(null);
            }}
            isInvalid={settingsError !== null}
            errorMessage={settingsError ?? undefined}
            styles={style({ width: 'full' })}
          />
          <div className={inlineCluster}>
            <Button
              size="S"
              variant="accent"
              isPending={savingSettings}
              isDisabled={savingSettings}
              onPress={() => void handleSave()}
            >
              Save Settings
            </Button>
            <Button
              size="S"
              variant="secondary"
              onPress={() => {
                setSettingsText(JSON.stringify(plugin.saved.settings ?? {}, null, 2));
                setSettingsError(null);
              }}
            >
              Reset
            </Button>
          </div>
        </div>
      ) : null}
    </article>
  );
}

export function PluginsSettingsTab() {
  const queryClient = useQueryClient();
  const restartRequired = useShellStore((state) => state.restartRequired);
  const markRestartRequired = useShellStore((state) => state.markRestartRequired);

  const [pendingHook, setPendingHook] = useState<{
    pluginId: string;
    name: string;
    hook: 'cleanup' | 'uninstall';
  } | null>(null);

  const pluginsQuery = useQuery({
    queryKey: ['host-plugins'],
    queryFn: () => hostFetchJson<PluginsResponse>('/api/web/plugins'),
    retry: false,
  });

  const toggleMutation = useMutation({
    mutationFn: async ({ id, enabled }: { id: string; enabled: boolean }) =>
      hostFetchJson<{ pluginId: string; enabled: boolean; restartRequired: boolean }>(
        `/api/web/plugins/${encodeURIComponent(id)}/enabled`,
        {
          method: 'POST',
          body: JSON.stringify({ enabled }),
        },
      ),
    onSuccess: (res) => {
      if (res.restartRequired) {
        markRestartRequired();
      }
      void queryClient.invalidateQueries({ queryKey: ['host-plugins'] });
      notifyHost({
        tone: 'positive',
        title: res.enabled ? 'Plugin enabled' : 'Plugin disabled',
        description: `${res.pluginId} updated. Restart the host to apply.`,
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: 'Failed to update plugin state',
        description: error instanceof Error ? error.message : 'Update failed.',
      });
    },
  });

  const hookMutation = useMutation({
    mutationFn: async ({ id, hook }: { id: string; hook: 'cleanup' | 'uninstall' }) =>
      hostFetchJson<{ pluginId: string; hook: string; completed: boolean }>(
        `/api/web/plugins/${encodeURIComponent(id)}/hooks/${encodeURIComponent(hook)}`,
        { method: 'POST' },
      ),
    onSuccess: (res) => {
      setPendingHook(null);
      void queryClient.invalidateQueries({ queryKey: ['host-plugins'] });
      notifyHost({
        tone: 'positive',
        title: 'Plugin hook completed',
        description: `Executed '${res.hook}' hook for ${res.pluginId}.`,
      });
    },
    onError: (error) => {
      setPendingHook(null);
      notifyHost({
        tone: 'negative',
        title: 'Plugin hook failed',
        description: error instanceof Error ? error.message : 'Hook invocation failed.',
      });
    },
  });

  const handleSaveSettings = async (id: string, parsedSettings: Record<string, unknown>) => {
    const res = await hostFetchJson<{ pluginId: string; restartRequired: boolean }>(
      `/api/web/plugins/${encodeURIComponent(id)}/settings`,
      {
        method: 'PUT',
        body: JSON.stringify(parsedSettings),
      },
    );
    if (res.restartRequired) {
      markRestartRequired();
    }
    void queryClient.invalidateQueries({ queryKey: ['host-plugins'] });
    notifyHost({
      tone: 'positive',
      title: 'Plugin settings saved',
      description: `Saved configuration for ${id}. Restart the host to apply.`,
    });
  };

  if (pluginsQuery.isLoading) {
    return (
      <div className={centerState}>
        <ProgressCircle aria-label="Loading plugins" isIndeterminate />
        <Text>Loading plugin catalog...</Text>
      </div>
    );
  }

  if (pluginsQuery.isError) {
    return (
      <InlineAlert variant="negative">
        <Heading>Unable to load plugins</Heading>
        <Content>
          {pluginsQuery.error instanceof ApiError
            ? pluginsQuery.error.message
            : pluginsQuery.error instanceof Error
              ? pluginsQuery.error.message
              : 'Failed to inspect plugins.'}
        </Content>
      </InlineAlert>
    );
  }

  const data = pluginsQuery.data;
  const tasksByPlugin = new Map<string, PluginTaskView[]>();
  for (const task of data?.tasks ?? []) {
    const list = tasksByPlugin.get(task.pluginId) ?? [];
    list.push(task);
    tasksByPlugin.set(task.pluginId, list);
  }

  return (
    <div className={stack}>
      <div className={rowBetween}>
        <Text styles={mutedText}>
          Enablement and JSON settings changes are stored losslessly and take effect after host
          restart.
        </Text>
        <ActionButton
          onPress={() => void pluginsQuery.refetch()}
          isDisabled={pluginsQuery.isFetching}
        >
          <Refresh />
          <Text>Refresh</Text>
        </ActionButton>
      </div>

      {restartRequired ? (
        <InlineAlert variant="notice">
          <Heading>Host restart required</Heading>
          <Content>
            Plugin enablement or configuration has changed. Restart the LazyTuiHub host process for
            new activation states to take effect.
          </Content>
        </InlineAlert>
      ) : null}

      {data?.discoveryError ? (
        <InlineAlert variant="negative">
          <Heading>Plugin discovery diagnostic</Heading>
          <Content>{data.discoveryError}</Content>
        </InlineAlert>
      ) : null}

      {(data?.plugins ?? []).map((plugin) => (
        <PluginRowCard
          key={plugin.saved.spec.id}
          plugin={plugin}
          tasks={tasksByPlugin.get(plugin.saved.spec.id) ?? []}
          busy={toggleMutation.isPending || hookMutation.isPending}
          onToggleEnabled={(id, enabled) => toggleMutation.mutate({ id, enabled })}
          onSaveSettings={handleSaveSettings}
          onRequestHook={(pluginId, name, hook) => setPendingHook({ pluginId, name, hook })}
        />
      ))}

      <DialogContainer onDismiss={() => setPendingHook(null)}>
        {pendingHook ? (
          <AlertDialog
            variant="destructive"
            title={`Run ${pendingHook.hook} hook?`}
            primaryActionLabel={`Run ${pendingHook.hook}`}
            cancelLabel="Cancel"
            onCancel={() => setPendingHook(null)}
            onPrimaryAction={() =>
              hookMutation.mutate({ id: pendingHook.pluginId, hook: pendingHook.hook })
            }
          >
            This will execute the explicit <strong>{pendingHook.hook}</strong> lifecycle hook for{' '}
            <strong>{pendingHook.name}</strong> (<code>{pendingHook.pluginId}</code>). This action
            may remove plugin-owned state or cached data.
          </AlertDialog>
        ) : null}
      </DialogContainer>
    </div>
  );
}
