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
import { HostMessage, type HostTranslateFn, useHostI18n } from '../../i18n';
import { formatHostError } from '../../services/apiClient';
import {
  configurePluginSettings,
  inspectPluginCatalog,
  invokePluginHook,
  setPluginEnabled,
} from '../../services/controlApi';
import { notifyHost, useShellStore } from '../../state/shellStore';
import type { PluginTaskView, PluginView } from '../../types/api';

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

function formatSettingsJson(settingsJson: string): string {
  const trimmed = settingsJson.trim();
  if (!trimmed) {
    return '{}';
  }
  try {
    return JSON.stringify(JSON.parse(trimmed), null, 2);
  } catch {
    return trimmed;
  }
}

function formatAvailabilityLabel(availability: string, t: HostTranslateFn): string {
  switch (availability.toLowerCase()) {
    case 'present':
      return t('plugins.availability.present');
    case 'missing':
      return t('plugins.availability.missing');
    case 'load-failed':
      return t('plugins.availability.loadFailed');
    default:
      return availability;
  }
}

function formatActivationLabel(activation: string, t: HostTranslateFn): string {
  switch (activation.toLowerCase()) {
    case 'active':
      return t('plugins.activation.active');
    case 'disabled':
      return t('plugins.activation.disabled');
    case 'blocked':
      return t('plugins.activation.blocked');
    case 'maintenance':
      return t('plugins.activation.maintenance');
    case 'inactive':
      return t('plugins.activation.inactive');
    case 'failed':
      return t('plugins.activation.failed');
    default:
      return activation;
  }
}

function formatTaskStateLabel(state: string, t: HostTranslateFn): string {
  switch (state.toLowerCase()) {
    case 'ready':
      return t('plugins.taskState.ready');
    case 'running':
      return t('plugins.taskState.running');
    case 'paused':
      return t('plugins.taskState.paused');
    case 'completed':
      return t('plugins.taskState.completed');
    case 'stopped':
      return t('plugins.taskState.stopped');
    case 'unavailable':
      return t('plugins.taskState.unavailable');
    case 'failed':
      return t('plugins.taskState.failed');
    case 'active':
      return t('plugins.taskState.active');
    case 'blocked':
      return t('plugins.taskState.blocked');
    default:
      return state;
  }
}

function taskStatusVariant(state: string): 'positive' | 'neutral' | 'notice' | 'negative' {
  switch (state.toLowerCase()) {
    case 'running':
    case 'active':
    case 'ready':
      return 'positive';
    case 'completed':
    case 'stopped':
      return 'neutral';
    case 'failed':
      return 'negative';
    default:
      return 'notice';
  }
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
  onSaveSettings: (id: string, settingsJson: string) => Promise<void>;
  onRequestHook: (id: string, name: string, hook: 'cleanup' | 'uninstall') => void;
  busy: boolean;
}) {
  const { locale, t } = useHostI18n();
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [settingsText, setSettingsText] = useState(() =>
    formatSettingsJson(plugin.saved.settingsJson),
  );
  const [settingsError, setSettingsError] = useState<string | null>(null);
  const [savingSettings, setSavingSettings] = useState(false);

  const spec = plugin.saved.spec;
  const declaration = plugin.saved.declaration;
  const canInvokeHooks =
    plugin.activation.toLowerCase() === 'active' ||
    plugin.activation.toLowerCase() === 'maintenance';
  const canInvokeUninstall =
    !spec.required &&
    (canInvokeHooks ||
      plugin.availability.toLowerCase() === 'missing' ||
      !declaration.hasUninstall);

  const handleSave = async () => {
    try {
      const parsed: unknown = JSON.parse(settingsText);
      if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) {
        setSettingsError(t('plugins.settingsObjectError'));
        return;
      }
      setSettingsError(null);
      setSavingSettings(true);
      await onSaveSettings(spec.id, JSON.stringify(parsed));
    } catch (error) {
      setSettingsError(formatHostError(error, t, t('plugins.invalidJson'), locale));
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
              {spec.displayName}
            </Heading>
            {spec.version ? (
              <Badge variant="neutral" fillStyle="subtle" size="S">
                v{spec.version}
              </Badge>
            ) : null}
            {spec.required ? (
              <Badge variant="informative" fillStyle="subtle" size="S">
                {t('plugins.requiredBadge')}
              </Badge>
            ) : null}
            <Badge variant="neutral" fillStyle="outline" size="S">
              {formatAvailabilityLabel(plugin.availability, t)}
            </Badge>
          </div>
          <div className={monoText}>{spec.id}</div>
        </div>

        <div className={inlineCluster}>
          <StatusLight variant={activationVariant(plugin.activation)}>
            {formatActivationLabel(plugin.activation, t)}
          </StatusLight>
          <Switch
            isSelected={plugin.saved.enabled}
            isDisabled={busy || spec.required}
            onChange={(next) => onToggleEnabled(spec.id, next)}
          >
            {t('plugins.enabledSwitch')}
          </Switch>
        </div>
      </div>

      {plugin.reason ? (
        <InlineAlert variant="notice">
          <Heading>{t('plugins.statusDiagnosticHeading')}</Heading>
          <Content>{plugin.reason}</Content>
        </InlineAlert>
      ) : null}

      <div className={inlineCluster}>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {t('plugins.count.nodes', { count: declaration.nodes.length })}
        </Badge>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {t('plugins.count.commandGroups', { count: declaration.commands.length })}
        </Badge>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {t('plugins.count.pages', { count: declaration.pages?.length ?? 0 })}
        </Badge>
        <Badge variant="neutral" fillStyle="subtle" size="S">
          {t('plugins.count.tasks', { count: tasks.length })}
        </Badge>
      </div>

      {tasks.length > 0 ? (
        <div className="lth-task-list">
          {tasks.map((task) => (
            <div key={`${task.pluginId}:${task.taskId}`} className="lth-task-row">
              <code>{task.taskId}</code>
              <StatusLight size="S" variant={taskStatusVariant(task.state)}>
                {formatTaskStateLabel(task.state, t)}
              </StatusLight>
              {task.detail ? <span className="lth-muted-inline">{task.detail}</span> : null}
            </div>
          ))}
        </div>
      ) : null}

      <Divider />

      <div className={rowBetween}>
        <ActionButton isQuiet size="S" onPress={() => setSettingsOpen((open) => !open)}>
          {settingsOpen ? <ChevronDown /> : <ChevronRight />}
          <Text>{t('plugins.settingsJson')}</Text>
        </ActionButton>

        <div className={inlineCluster}>
          {declaration.hasCleanup ? (
            <Button
              size="S"
              variant="secondary"
              isDisabled={!canInvokeHooks || busy}
              onPress={() => onRequestHook(spec.id, spec.displayName, 'cleanup')}
            >
              {t('plugins.runCleanupHook')}
            </Button>
          ) : null}
          {!spec.required ? (
            <Button
              size="S"
              variant="negative"
              fillStyle="outline"
              isDisabled={!canInvokeUninstall || busy}
              onPress={() => onRequestHook(spec.id, spec.displayName, 'uninstall')}
            >
              {t('plugins.runUninstallHook')}
            </Button>
          ) : null}
        </div>
      </div>

      {settingsOpen ? (
        <div className={stack}>
          <TextArea
            label={t('plugins.settingsJsonLabel', { name: spec.displayName })}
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
              {t('plugins.saveSettings')}
            </Button>
            <Button
              size="S"
              variant="secondary"
              onPress={() => {
                setSettingsText(formatSettingsJson(plugin.saved.settingsJson));
                setSettingsError(null);
              }}
            >
              {t('common.reset')}
            </Button>
          </div>
        </div>
      ) : null}
    </article>
  );
}

export function PluginsSettingsTab() {
  const { locale, t } = useHostI18n();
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
    queryFn: inspectPluginCatalog,
    retry: false,
  });

  const toggleMutation = useMutation({
    mutationFn: ({ id, enabled }: { id: string; enabled: boolean }) =>
      setPluginEnabled(id, enabled),
    onSuccess: (res) => {
      if (res.restartRequired) {
        markRestartRequired();
      }
      void queryClient.invalidateQueries({ queryKey: ['host-plugins'] });
      notifyHost({
        tone: 'positive',
        title: res.enabled ? t('plugins.toast.enabledTitle') : t('plugins.toast.disabledTitle'),
        description: t('plugins.toast.toggleDesc', { pluginId: res.pluginId }),
      });
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: t('plugins.toast.toggleFailedTitle'),
        description: formatHostError(error, t, t('plugins.toast.toggleFailedFallback'), locale),
      });
    },
  });

  const hookMutation = useMutation({
    mutationFn: ({ id, hook }: { id: string; hook: 'cleanup' | 'uninstall' }) =>
      invokePluginHook(id, hook),
    onSuccess: (res) => {
      setPendingHook(null);
      void queryClient.invalidateQueries({ queryKey: ['host-plugins'] });
      notifyHost({
        tone: 'positive',
        title: t('plugins.toast.hookCompletedTitle'),
        description: t('plugins.toast.hookCompletedDesc', {
          hook: res.hook,
          pluginId: res.pluginId,
        }),
      });
    },
    onError: (error) => {
      setPendingHook(null);
      notifyHost({
        tone: 'negative',
        title: t('plugins.toast.hookFailedTitle'),
        description: formatHostError(error, t, t('plugins.toast.hookFailedFallback'), locale),
      });
    },
  });

  const handleSaveSettings = async (id: string, settingsJson: string) => {
    const res = await configurePluginSettings(id, settingsJson);
    if (res.restartRequired) {
      markRestartRequired();
    }
    void queryClient.invalidateQueries({ queryKey: ['host-plugins'] });
    notifyHost({
      tone: 'positive',
      title: t('plugins.toast.settingsSavedTitle'),
      description: t('plugins.toast.settingsSavedDesc', { pluginId: id }),
    });
  };

  if (pluginsQuery.isLoading) {
    return (
      <div className={centerState}>
        <ProgressCircle aria-label={t('plugins.loadingAria')} isIndeterminate />
        <Text>{t('plugins.loadingText')}</Text>
      </div>
    );
  }

  if (pluginsQuery.isError) {
    return (
      <InlineAlert variant="negative">
        <Heading>{t('plugins.loadFailedHeading')}</Heading>
        <Content>
          {formatHostError(pluginsQuery.error, t, t('plugins.loadFailedFallback'), locale)}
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
        <Text styles={mutedText}>{t('plugins.subtitle')}</Text>
        <ActionButton
          onPress={() => void pluginsQuery.refetch()}
          isDisabled={pluginsQuery.isFetching}
        >
          <Refresh />
          <Text>{t('common.refresh')}</Text>
        </ActionButton>
      </div>

      {restartRequired ? (
        <InlineAlert variant="notice">
          <Heading>{t('plugins.restartHeading')}</Heading>
          <Content>{t('plugins.restartBody')}</Content>
        </InlineAlert>
      ) : null}

      {data?.discoveryError ? (
        <InlineAlert variant="negative">
          <Heading>{t('plugins.discoveryErrorHeading')}</Heading>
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
            title={t('plugins.hookDialog.title', { hook: pendingHook.hook })}
            primaryActionLabel={t('plugins.hookDialog.primary', { hook: pendingHook.hook })}
            cancelLabel={t('common.cancel')}
            onCancel={() => setPendingHook(null)}
            onPrimaryAction={() =>
              hookMutation.mutate({ id: pendingHook.pluginId, hook: pendingHook.hook })
            }
          >
            <HostMessage
              id="plugins.hookDialog.body"
              values={{
                hook: pendingHook.hook,
                name: pendingHook.name,
                pluginId: pendingHook.pluginId,
                strong: (chunks) => <strong>{chunks}</strong>,
                code: (chunks) => <code>{chunks}</code>,
              }}
            />
          </AlertDialog>
        ) : null}
      </DialogContainer>
    </div>
  );
}
