import {
  ActionButton,
  Badge,
  Button,
  ButtonGroup,
  Cell,
  Column,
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
  Row,
  SegmentedControl,
  SegmentedControlItem,
  StatusLight,
  TableBody,
  TableHeader,
  TableView,
  Text,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useEffect, useMemo, useState } from 'react';
import { useHostI18n } from '../../i18n';
import { formatHostError, revokeSession } from '../../services/apiClient';
import {
  addAccessUser,
  assignDeviceOwner,
  configureAccessGrant,
  inspectAccess,
  inspectCluster,
} from '../../services/controlApi';
import { notifyHost, useShellStore } from '../../state/shellStore';
import type { AccessGrantMode, BootstrapResponse, ManagedUserInfo } from '../../types/api';

interface AccountSettingsTabProps {
  bootstrap: BootstrapResponse;
}

const sectionCard = style({
  backgroundColor: 'base',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'xl',
  padding: 20,
  display: 'flex',
  flexDirection: 'column',
  gap: 16,
});

const rowBetween = style({
  display: 'flex',
  alignItems: 'center',
  justifyContent: 'space-between',
  gap: 16,
  flexWrap: 'wrap',
});

const inlineCluster = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const accountForm = style({
  display: 'flex',
  alignItems: 'end',
  gap: 12,
  flexWrap: 'wrap',
});

const dialogFormStack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  width: 'full',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const monoText = style({
  font: 'code-xs',
  color: 'body',
});

const previewBox = style({
  padding: 12,
  borderRadius: 'default',
  backgroundColor: 'layer-1',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  font: 'code-xs',
  wordBreak: 'break-all',
});

const centerRow = style({
  display: 'flex',
  alignItems: 'center',
  gap: 12,
  paddingY: 8,
});

type GrantPresetKey =
  | 'articles'
  | 'rss'
  | 'games'
  | 'games-connections'
  | 'calendar'
  | 'calendar-connections'
  | 'custom';

const GRANT_PRESETS: Record<
  Exclude<GrantPresetKey, 'custom'>,
  { pluginId: string; collection: string }
> = {
  articles: { pluginId: 'lazytuihub.plugin.tuihub.articles', collection: 'articles' },
  rss: { pluginId: 'lazytuihub.plugin.tuihub.rss', collection: 'feeds' },
  games: { pluginId: 'lazytuihub.plugin.tuihub.games', collection: 'games' },
  'games-connections': { pluginId: 'lazytuihub.plugin.tuihub.games', collection: 'connections' },
  calendar: { pluginId: 'lazytuihub.plugin.tuihub.calendar', collection: 'calendars' },
  'calendar-connections': {
    pluginId: 'lazytuihub.plugin.tuihub.calendar',
    collection: 'connections',
  },
};

function formatSessionExpiry(iso: string, locale: string): string {
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) {
    return iso;
  }
  return new Intl.DateTimeFormat(locale, {
    dateStyle: 'medium',
    timeStyle: 'short',
  }).format(parsed);
}

function extractSharedAccounts(bootstrap: BootstrapResponse): string[] {
  const seen = new Set<string>();
  const prefix = 'lazytuihub://';
  for (const grant of bootstrap.session.grants) {
    if (!grant.uri.startsWith(prefix)) {
      continue;
    }
    const segments = grant.uri.slice(prefix.length).split('/');
    if (segments.length >= 3 && segments[0] !== 'core' && segments[1] === 'accounts') {
      const candidate = decodeURIComponent(segments[2]);
      if (candidate && candidate !== bootstrap.session.account) {
        seen.add(candidate);
      }
    }
  }
  return Array.from(seen).sort();
}

function CreateUserDialog({ onClose, onSuccess }: { onClose: () => void; onSuccess: () => void }) {
  const { locale, t } = useHostI18n();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [errorText, setErrorText] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: () => addAccessUser(username.trim(), password),
    onSuccess: (created) => {
      notifyHost({
        tone: 'positive',
        title: t('settings.access.createUserSuccess', { username: created.username }),
      });
      onSuccess();
      onClose();
    },
    onError: (error) => {
      setErrorText(formatHostError(error, t, t('common.requestFailed'), locale));
    },
  });

  const handleSubmit = (event?: FormEvent<HTMLFormElement>) => {
    event?.preventDefault();
    if (!username.trim() || !password) {
      setErrorText(t('settings.access.missingFields'));
      return;
    }
    setErrorText(null);
    mutation.mutate();
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('settings.access.createUserDialogTitle')}</Heading>
      <Content>
        <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
          <div className={dialogFormStack}>
            {errorText ? (
              <InlineAlert variant="negative">
                <Content>{errorText}</Content>
              </InlineAlert>
            ) : null}
            <TextField
              label={t('auth.usernameLabel')}
              isRequired
              autoFocus
              value={username}
              onChange={setUsername}
              styles={style({ width: 'full' })}
            />
            <TextField
              label={t('auth.passwordLabel')}
              type="password"
              isRequired
              value={password}
              onChange={setPassword}
              styles={style({ width: 'full' })}
            />
          </div>
        </Form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={mutation.isPending}>
          {t('common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={mutation.isPending}
          isDisabled={mutation.isPending}
          onPress={() => handleSubmit()}
        >
          {t('common.create')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

function AssignDeviceDialog({
  users,
  suggestedDevices,
  onClose,
  onSuccess,
}: {
  users: readonly ManagedUserInfo[];
  suggestedDevices: readonly string[];
  onClose: () => void;
  onSuccess: () => void;
}) {
  const { locale, t } = useHostI18n();
  const [device, setDevice] = useState(suggestedDevices[0] ?? '');
  const [username, setUsername] = useState(users[0]?.username ?? '');
  const [errorText, setErrorText] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: () => assignDeviceOwner(device.trim(), username.trim()),
    onSuccess: (updated) => {
      notifyHost({
        tone: 'positive',
        title: t('settings.access.assignDeviceSuccess', {
          device: updated.device,
          username: updated.ownerUsername,
        }),
      });
      onSuccess();
      onClose();
    },
    onError: (error) => {
      setErrorText(formatHostError(error, t, t('common.requestFailed'), locale));
    },
  });

  const handleSubmit = (event?: FormEvent<HTMLFormElement>) => {
    event?.preventDefault();
    if (!device.trim() || !username.trim()) {
      setErrorText(t('settings.access.missingFields'));
      return;
    }
    setErrorText(null);
    mutation.mutate();
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('settings.access.assignDeviceDialogTitle')}</Heading>
      <Content>
        <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
          <div className={dialogFormStack}>
            {errorText ? (
              <InlineAlert variant="negative">
                <Content>{errorText}</Content>
              </InlineAlert>
            ) : null}
            <TextField
              label={t('settings.access.deviceIdLabel')}
              placeholder={t('settings.access.deviceIdPlaceholder')}
              isRequired
              autoFocus
              value={device}
              onChange={setDevice}
              styles={style({ width: 'full' })}
            />
            {suggestedDevices.length > 0 ? (
              <div className={inlineCluster}>
                <Text styles={mutedText}>{t('settings.access.deviceSuggestions')}:</Text>
                {suggestedDevices.map((candidate) => (
                  <ActionButton
                    key={candidate}
                    size="S"
                    isQuiet={device !== candidate}
                    onPress={() => setDevice(candidate)}
                  >
                    {candidate}
                  </ActionButton>
                ))}
              </div>
            ) : null}
            {users.length > 0 ? (
              <Picker
                label={t('settings.access.ownerUsernameLabel')}
                isRequired
                selectedKey={username || null}
                onSelectionChange={(key) => {
                  if (typeof key === 'string') {
                    setUsername(key);
                  }
                }}
                styles={style({ width: 'full' })}
              >
                {users.map((user) => (
                  <PickerItem key={user.username} id={user.username} textValue={user.username}>
                    {user.username}
                  </PickerItem>
                ))}
              </Picker>
            ) : (
              <TextField
                label={t('settings.access.ownerUsernameLabel')}
                isRequired
                value={username}
                onChange={setUsername}
                styles={style({ width: 'full' })}
              />
            )}
          </div>
        </Form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={mutation.isPending}>
          {t('common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={mutation.isPending}
          isDisabled={mutation.isPending}
          onPress={() => handleSubmit()}
        >
          {t('common.save')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

function GrantAccessDialog({
  accountId,
  canManageAccountGrants,
  ownedDevices,
  users,
  onClose,
  onSuccess,
}: {
  accountId: string;
  canManageAccountGrants: boolean;
  ownedDevices: readonly string[];
  users: readonly ManagedUserInfo[];
  onClose: () => void;
  onSuccess: () => void;
}) {
  const { locale, t } = useHostI18n();
  const initialScope: 'plugin' | 'device' | 'custom' = canManageAccountGrants
    ? 'plugin'
    : ownedDevices.length > 0
      ? 'device'
      : 'custom';
  const [scope, setScope] = useState<'plugin' | 'device' | 'custom'>(initialScope);
  const [username, setUsername] = useState(users[0]?.username ?? '');
  const [preset, setPreset] = useState<GrantPresetKey>('articles');
  const [pluginId, setPluginId] = useState(GRANT_PRESETS.articles.pluginId);
  const [collection, setCollection] = useState(GRANT_PRESETS.articles.collection);
  const [itemId, setItemId] = useState('');
  const [deviceId, setDeviceId] = useState(ownedDevices[0] ?? '');
  const [customUri, setCustomUri] = useState('');
  const [mode, setMode] = useState<Exclude<AccessGrantMode, 'none'>>('read');
  const [errorText, setErrorText] = useState<string | null>(null);

  const builtUri = useMemo(() => {
    if (scope === 'custom') {
      return customUri.trim();
    }
    if (scope === 'device') {
      const dev = deviceId.trim();
      return dev ? `lazytuihub://core/devices/${encodeURIComponent(dev)}/jobs` : '';
    }
    const plug = pluginId.trim();
    const col = collection.trim();
    if (!plug || !col) {
      return '';
    }
    const base = `lazytuihub://${encodeURIComponent(plug)}/accounts/${encodeURIComponent(accountId)}/${encodeURIComponent(col)}`;
    const item = itemId.trim();
    return item ? `${base}/${encodeURIComponent(item)}` : base;
  }, [accountId, collection, customUri, deviceId, itemId, pluginId, scope]);

  const mutation = useMutation({
    mutationFn: () => configureAccessGrant(username.trim(), builtUri, mode),
    onSuccess: (updated) => {
      notifyHost({
        tone: 'positive',
        title: t('settings.access.grantSuccess', { username: updated.username }),
        description: updated.uri,
      });
      onSuccess();
      onClose();
    },
    onError: (error) => {
      setErrorText(formatHostError(error, t, t('common.requestFailed'), locale));
    },
  });

  const handleSubmit = (event?: FormEvent<HTMLFormElement>) => {
    event?.preventDefault();
    if (!username.trim() || !builtUri) {
      setErrorText(t('settings.access.missingFields'));
      return;
    }
    setErrorText(null);
    mutation.mutate();
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('settings.access.grantDialogTitle')}</Heading>
      <Content>
        <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
          <div className={dialogFormStack}>
            {errorText ? (
              <InlineAlert variant="negative">
                <Content>{errorText}</Content>
              </InlineAlert>
            ) : null}

            {users.length > 0 ? (
              <Picker
                label={t('settings.access.targetUsernameLabel')}
                isRequired
                selectedKey={username || null}
                onSelectionChange={(key) => {
                  if (typeof key === 'string') {
                    setUsername(key);
                  }
                }}
                styles={style({ width: 'full' })}
              >
                {users.map((user) => (
                  <PickerItem key={user.username} id={user.username} textValue={user.username}>
                    {user.username}
                  </PickerItem>
                ))}
              </Picker>
            ) : (
              <TextField
                label={t('settings.access.targetUsernameLabel')}
                placeholder={t('settings.access.targetUsernamePlaceholder')}
                isRequired
                autoFocus
                value={username}
                onChange={setUsername}
                styles={style({ width: 'full' })}
              />
            )}

            <SegmentedControl
              aria-label={t('settings.access.grantScopeLabel')}
              selectedKey={scope}
              onSelectionChange={(key) => {
                if (key === 'plugin' || key === 'device' || key === 'custom') {
                  setScope(key);
                }
              }}
            >
              <SegmentedControlItem id="plugin" isDisabled={!canManageAccountGrants}>
                {t('settings.access.grantScopePlugin')}
              </SegmentedControlItem>
              <SegmentedControlItem id="device" isDisabled={ownedDevices.length === 0}>
                {t('settings.access.grantScopeDevice')}
              </SegmentedControlItem>
              <SegmentedControlItem id="custom">
                {t('settings.access.grantScopeCustom')}
              </SegmentedControlItem>
            </SegmentedControl>

            {scope === 'plugin' ? (
              <>
                <Picker
                  label={t('settings.access.grantPluginLabel')}
                  selectedKey={preset}
                  onSelectionChange={(key) => {
                    if (typeof key !== 'string') {
                      return;
                    }
                    const next = key as GrantPresetKey;
                    setPreset(next);
                    if (next !== 'custom') {
                      setPluginId(GRANT_PRESETS[next].pluginId);
                      setCollection(GRANT_PRESETS[next].collection);
                    }
                  }}
                  styles={style({ width: 'full' })}
                >
                  <PickerItem id="articles" textValue={t('settings.access.presetArticles')}>
                    {t('settings.access.presetArticles')}
                  </PickerItem>
                  <PickerItem id="rss" textValue={t('settings.access.presetRss')}>
                    {t('settings.access.presetRss')}
                  </PickerItem>
                  <PickerItem id="games" textValue={t('settings.access.presetGames')}>
                    {t('settings.access.presetGames')}
                  </PickerItem>
                  <PickerItem
                    id="games-connections"
                    textValue={t('settings.access.presetGamesConn')}
                  >
                    {t('settings.access.presetGamesConn')}
                  </PickerItem>
                  <PickerItem id="calendar" textValue={t('settings.access.presetCalendar')}>
                    {t('settings.access.presetCalendar')}
                  </PickerItem>
                  <PickerItem
                    id="calendar-connections"
                    textValue={t('settings.access.presetCalendarConn')}
                  >
                    {t('settings.access.presetCalendarConn')}
                  </PickerItem>
                  <PickerItem id="custom" textValue={t('settings.access.presetCustom')}>
                    {t('settings.access.presetCustom')}
                  </PickerItem>
                </Picker>
                {preset === 'custom' ? (
                  <>
                    <TextField
                      label={t('settings.access.grantPluginIdLabel')}
                      isRequired
                      value={pluginId}
                      onChange={setPluginId}
                      styles={style({ width: 'full' })}
                    />
                    <TextField
                      label={t('settings.access.grantCollectionLabel')}
                      isRequired
                      value={collection}
                      onChange={setCollection}
                      styles={style({ width: 'full' })}
                    />
                  </>
                ) : null}
                <TextField
                  label={t('settings.access.grantItemOptionalLabel')}
                  placeholder={t('settings.access.grantItemOptionalPlaceholder')}
                  value={itemId}
                  onChange={setItemId}
                  styles={style({ width: 'full' })}
                />
              </>
            ) : null}

            {scope === 'device' ? (
              <Picker
                label={t('settings.access.grantDeviceLabel')}
                isRequired
                selectedKey={deviceId || null}
                onSelectionChange={(key) => {
                  if (typeof key === 'string') {
                    setDeviceId(key);
                  }
                }}
                styles={style({ width: 'full' })}
              >
                {ownedDevices.map((dev) => (
                  <PickerItem key={dev} id={dev} textValue={dev}>
                    {dev}
                  </PickerItem>
                ))}
              </Picker>
            ) : null}

            {scope === 'custom' ? (
              <TextField
                label={t('settings.access.grantCustomUriLabel')}
                placeholder={t('settings.access.grantCustomUriPlaceholder')}
                isRequired
                value={customUri}
                onChange={setCustomUri}
                styles={style({ width: 'full' })}
              />
            ) : null}

            <SegmentedControl
              aria-label={t('settings.access.grantModeLabel')}
              selectedKey={mode}
              onSelectionChange={(key) => {
                if (key === 'read' || key === 'write' || key === 'read-write') {
                  setMode(key);
                }
              }}
            >
              <SegmentedControlItem id="read">
                {t('settings.access.grantModeRead')}
              </SegmentedControlItem>
              <SegmentedControlItem id="write">
                {t('settings.access.grantModeWrite')}
              </SegmentedControlItem>
              <SegmentedControlItem id="read-write">
                {t('settings.access.grantModeReadWrite')}
              </SegmentedControlItem>
            </SegmentedControl>

            {builtUri ? (
              <div>
                <Text styles={mutedText}>{t('settings.access.grantPreviewLabel')}</Text>
                <div className={previewBox}>{builtUri}</div>
              </div>
            ) : null}
          </div>
        </Form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" onPress={onClose} isDisabled={mutation.isPending}>
          {t('common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={mutation.isPending}
          isDisabled={mutation.isPending}
          onPress={() => handleSubmit()}
        >
          {t('common.save')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

export function AccountSettingsTab({ bootstrap }: AccountSettingsTabProps) {
  const { locale, t } = useHostI18n();
  const queryClient = useQueryClient();
  const authToken = useShellStore((state) => state.authToken);
  const selectedAccount = useShellStore((state) => state.selectedAccount);
  const setSelectedAccount = useShellStore((state) => state.setSelectedAccount);
  const clearSession = useShellStore((state) => state.clearSession);

  const [accountDraft, setAccountDraft] = useState<string>(selectedAccount ?? '');
  const [signingOut, setSigningOut] = useState(false);
  const [activeDialog, setActiveDialog] = useState<
    'create-user' | 'assign-device' | 'grant' | null
  >(null);

  useEffect(() => {
    setAccountDraft(selectedAccount ?? '');
  }, [selectedAccount]);

  const accessQuery = useQuery({
    queryKey: ['host-access', authToken ?? 'local', selectedAccount ?? 'default'],
    queryFn: inspectAccess,
    enabled: bootstrap.accessEnabled,
    retry: false,
  });

  const clusterQuery = useQuery({
    queryKey: ['host-cluster-device-suggestions'],
    queryFn: inspectCluster,
    enabled:
      bootstrap.accessEnabled &&
      Boolean(accessQuery.data?.canManageDevices) &&
      bootstrap.session.canManageOperations,
    retry: false,
  });

  const refreshAccessQueries = () => {
    void queryClient.invalidateQueries({ queryKey: ['host-access'] });
    void queryClient.invalidateQueries({ queryKey: ['host-bootstrap'] });
  };

  const revokeMutation = useMutation({
    mutationFn: (grant: { username: string; uri: string }) =>
      configureAccessGrant(grant.username, grant.uri, 'none'),
    onSuccess: (updated) => {
      notifyHost({
        tone: 'info',
        title: t('settings.access.revokeSuccess', { username: updated.username }),
        description: updated.uri,
      });
      refreshAccessQueries();
    },
    onError: (error) => {
      notifyHost({
        tone: 'negative',
        title: t('common.requestFailed'),
        description: formatHostError(error, t, t('common.requestFailed'), locale),
      });
    },
  });

  const handleSwitchAccount = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const target = accountDraft.trim() || null;
    setSelectedAccount(target);
    void queryClient.invalidateQueries();
    notifyHost({
      tone: 'info',
      title: t('settings.account.accountUpdatedTitle'),
      description: target
        ? t('settings.account.accountUpdatedOverride', { account: target })
        : t('settings.account.accountUpdatedPersonal'),
    });
  };

  const handleSignOut = async () => {
    setSigningOut(true);
    try {
      await revokeSession();
    } catch (error) {
      notifyHost({
        tone: 'notice',
        title: t('settings.account.revokeNoticeTitle'),
        description: formatHostError(error, t, t('settings.account.revokeNoticeFallback'), locale),
      });
    } finally {
      clearSession('signed_out');
      queryClient.clear();
      setSigningOut(false);
    }
  };

  const suggestedDevices = useMemo(() => {
    const names = new Set<string>();
    if (bootstrap.cluster.id) {
      names.add(bootstrap.cluster.id);
    }
    for (const peer of clusterQuery.data?.peers ?? []) {
      if (peer.id) {
        names.add(peer.id);
      }
    }
    return Array.from(names).sort();
  }, [bootstrap.cluster.id, clusterQuery.data?.peers]);

  const sharedAccounts = useMemo(() => extractSharedAccounts(bootstrap), [bootstrap]);
  const session = bootstrap.session;
  const access = accessQuery.data;

  return (
    <>
      <section className={sectionCard}>
        <div className={rowBetween}>
          <div>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {session.username}
              </Heading>
              <Badge variant="informative" fillStyle="subtle">
                {t('settings.account.accountBadge', { account: session.account })}
              </Badge>
              {session.ownsAccount ? (
                <Badge variant="positive" fillStyle="subtle">
                  {t('settings.account.ownerBadge')}
                </Badge>
              ) : null}
              {session.canManageOperations ? (
                <Badge variant="neutral" fillStyle="subtle">
                  {t('settings.account.operationsWriteBadge')}
                </Badge>
              ) : null}
            </div>
            <Text styles={mutedText}>
              {bootstrap.accessEnabled
                ? session.expireTime
                  ? t('settings.account.sessionExpires', {
                      time: formatSessionExpiry(session.expireTime, locale),
                    })
                  : t('settings.account.authenticatedSession')
                : t('settings.account.localMode')}
            </Text>
          </div>

          {bootstrap.accessEnabled ? (
            <Button
              variant="negative"
              isPending={signingOut}
              isDisabled={signingOut}
              onPress={() => void handleSignOut()}
            >
              {t('auth.signOutButton')}
            </Button>
          ) : null}
        </div>

        {bootstrap.accessEnabled ? (
          <>
            <Divider />
            <form onSubmit={handleSwitchAccount} className={accountForm}>
              <TextField
                label={t('settings.account.overrideLabel')}
                value={accountDraft}
                onChange={setAccountDraft}
                placeholder={t('settings.account.overridePlaceholder')}
                styles={style({ minWidth: '[280px]', flexGrow: 1 })}
              />
              <Button type="submit" variant="secondary">
                {t('settings.account.switchAccount')}
              </Button>
              {selectedAccount ? (
                <Button
                  variant="secondary"
                  fillStyle="outline"
                  onPress={() => {
                    setAccountDraft('');
                    setSelectedAccount(null);
                    void queryClient.invalidateQueries();
                  }}
                >
                  {t('shell.usePersonalAccount')}
                </Button>
              ) : null}
            </form>

            {sharedAccounts.length > 0 ? (
              <div className={inlineCluster}>
                <Text styles={mutedText}>{t('settings.access.quickSwitchLabel')}:</Text>
                {sharedAccounts.map((acc) => (
                  <ActionButton
                    key={acc}
                    size="S"
                    onPress={() => {
                      setAccountDraft(acc);
                      setSelectedAccount(acc);
                      void queryClient.invalidateQueries();
                    }}
                  >
                    {acc}
                  </ActionButton>
                ))}
              </div>
            ) : null}
          </>
        ) : null}
      </section>

      {bootstrap.accessEnabled && accessQuery.isLoading ? (
        <section className={sectionCard}>
          <div className={centerRow}>
            <ProgressCircle
              size="S"
              aria-label={t('settings.access.loadingAria')}
              isIndeterminate
            />
            <Text>{t('settings.access.loadingText')}</Text>
          </div>
        </section>
      ) : null}

      {bootstrap.accessEnabled && accessQuery.isError ? (
        <InlineAlert variant="negative">
          <Heading>{t('settings.access.loadFailedHeading')}</Heading>
          <Content>
            {formatHostError(accessQuery.error, t, t('common.requestFailed'), locale)}
          </Content>
        </InlineAlert>
      ) : null}

      {access && (access.canManageAccountGrants || access.ownedDevices.length > 0) ? (
        <section className={sectionCard}>
          <div className={rowBetween}>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {t('settings.access.issuedTitle')}
              </Heading>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.grants.count', { count: access.issuedGrants.length })}
              </Badge>
            </div>
            <Button variant="accent" onPress={() => setActiveDialog('grant')}>
              {t('settings.access.grantButton')}
            </Button>
          </div>

          {access.issuedGrants.length === 0 ? (
            <Text styles={mutedText}>{t('settings.access.issuedEmpty')}</Text>
          ) : (
            <TableView
              aria-label={t('settings.access.issuedTableAria')}
              styles={style({ width: 'full' })}
            >
              <TableHeader>
                <Column id="username" isRowHeader>
                  {t('settings.access.colUsername')}
                </Column>
                <Column id="uri">{t('settings.grants.colUri')}</Column>
                <Column id="read">{t('settings.grants.colRead')}</Column>
                <Column id="write">{t('settings.grants.colWrite')}</Column>
                <Column id="action">{t('settings.access.colAction')}</Column>
              </TableHeader>
              <TableBody items={access.issuedGrants}>
                {(grant) => (
                  <Row
                    id={`${grant.username}:${grant.uri}`}
                    textValue={`${grant.username} ${grant.uri}`}
                  >
                    <Cell>{grant.username}</Cell>
                    <Cell>
                      <span className={monoText}>{grant.uri}</span>
                    </Cell>
                    <Cell>
                      <StatusLight size="S" variant={grant.canRead ? 'positive' : 'neutral'}>
                        {grant.canRead ? t('common.allowed') : t('common.denied')}
                      </StatusLight>
                    </Cell>
                    <Cell>
                      <StatusLight size="S" variant={grant.canWrite ? 'positive' : 'neutral'}>
                        {grant.canWrite ? t('common.allowed') : t('common.denied')}
                      </StatusLight>
                    </Cell>
                    <Cell>
                      <ActionButton
                        size="S"
                        isQuiet
                        isDisabled={revokeMutation.isPending}
                        onPress={() =>
                          revokeMutation.mutate({ username: grant.username, uri: grant.uri })
                        }
                      >
                        {t('common.revoke')}
                      </ActionButton>
                    </Cell>
                  </Row>
                )}
              </TableBody>
            </TableView>
          )}
        </section>
      ) : null}

      {access?.canManageUsers ? (
        <section className={sectionCard}>
          <div className={rowBetween}>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {t('settings.access.usersTitle')}
              </Heading>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.access.usersCount', { count: access.users.length })}
              </Badge>
            </div>
            <Button variant="secondary" onPress={() => setActiveDialog('create-user')}>
              {t('settings.access.createUserButton')}
            </Button>
          </div>

          {access.users.length === 0 ? (
            <Text styles={mutedText}>{t('settings.access.usersEmpty')}</Text>
          ) : (
            <TableView
              aria-label={t('settings.access.usersTableAria')}
              styles={style({ width: 'full' })}
            >
              <TableHeader>
                <Column id="username" isRowHeader>
                  {t('settings.access.colUsername')}
                </Column>
                <Column id="account">{t('settings.access.colAccount')}</Column>
              </TableHeader>
              <TableBody items={access.users}>
                {(user) => (
                  <Row id={user.userId} textValue={user.username}>
                    <Cell>{user.username}</Cell>
                    <Cell>
                      <span className={monoText}>{user.account}</span>
                    </Cell>
                  </Row>
                )}
              </TableBody>
            </TableView>
          )}
        </section>
      ) : null}

      {access?.canManageDevices ? (
        <section className={sectionCard}>
          <div className={rowBetween}>
            <div className={inlineCluster}>
              <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
                {t('settings.access.devicesTitle')}
              </Heading>
              <Badge variant="neutral" fillStyle="subtle">
                {t('settings.access.devicesCount', { count: access.devices.length })}
              </Badge>
            </div>
            <Button variant="secondary" onPress={() => setActiveDialog('assign-device')}>
              {t('settings.access.assignDeviceButton')}
            </Button>
          </div>

          {access.devices.length === 0 ? (
            <Text styles={mutedText}>{t('settings.access.devicesEmpty')}</Text>
          ) : (
            <TableView
              aria-label={t('settings.access.devicesTableAria')}
              styles={style({ width: 'full' })}
            >
              <TableHeader>
                <Column id="device" isRowHeader>
                  {t('settings.access.colDevice')}
                </Column>
                <Column id="owner">{t('settings.access.colOwner')}</Column>
                <Column id="account">{t('settings.access.colAccount')}</Column>
              </TableHeader>
              <TableBody items={access.devices}>
                {(dev) => (
                  <Row id={dev.device} textValue={`${dev.device} ${dev.ownerUsername}`}>
                    <Cell>
                      <span className={monoText}>{dev.device}</span>
                    </Cell>
                    <Cell>{dev.ownerUsername}</Cell>
                    <Cell>
                      <span className={monoText}>{dev.ownerAccount}</span>
                    </Cell>
                  </Row>
                )}
              </TableBody>
            </TableView>
          )}
        </section>
      ) : null}

      <section className={sectionCard}>
        <div className={rowBetween}>
          <Heading level={3} styles={style({ margin: 0, font: 'heading-sm' })}>
            {t('settings.grants.title')}
          </Heading>
          <Badge variant="neutral" fillStyle="subtle">
            {t('settings.grants.count', { count: session.grants.length })}
          </Badge>
        </div>

        {session.grants.length === 0 ? (
          <InlineAlert variant="informative">
            <Heading>{t('settings.grants.emptyHeading')}</Heading>
            <Content>
              {session.ownsAccount
                ? t('settings.grants.emptyOwner')
                : t('settings.grants.emptyOther')}
            </Content>
          </InlineAlert>
        ) : (
          <TableView aria-label={t('settings.grants.tableAria')} styles={style({ width: 'full' })}>
            <TableHeader>
              <Column id="uri" isRowHeader>
                {t('settings.grants.colUri')}
              </Column>
              <Column id="read">{t('settings.grants.colRead')}</Column>
              <Column id="write">{t('settings.grants.colWrite')}</Column>
            </TableHeader>
            <TableBody items={session.grants}>
              {(grant) => (
                <Row id={grant.uri} textValue={grant.uri}>
                  <Cell>
                    <span className={monoText}>{grant.uri}</span>
                  </Cell>
                  <Cell>
                    <StatusLight size="S" variant={grant.canRead ? 'positive' : 'neutral'}>
                      {grant.canRead ? t('common.allowed') : t('common.denied')}
                    </StatusLight>
                  </Cell>
                  <Cell>
                    <StatusLight size="S" variant={grant.canWrite ? 'positive' : 'neutral'}>
                      {grant.canWrite ? t('common.allowed') : t('common.denied')}
                    </StatusLight>
                  </Cell>
                </Row>
              )}
            </TableBody>
          </TableView>
        )}
      </section>

      <DialogContainer onDismiss={() => setActiveDialog(null)}>
        {activeDialog === 'create-user' ? (
          <CreateUserDialog
            onClose={() => setActiveDialog(null)}
            onSuccess={refreshAccessQueries}
          />
        ) : null}
        {activeDialog === 'assign-device' ? (
          <AssignDeviceDialog
            users={access?.users ?? []}
            suggestedDevices={suggestedDevices}
            onClose={() => setActiveDialog(null)}
            onSuccess={refreshAccessQueries}
          />
        ) : null}
        {activeDialog === 'grant' ? (
          <GrantAccessDialog
            accountId={session.account}
            canManageAccountGrants={Boolean(access?.canManageAccountGrants)}
            ownedDevices={access?.ownedDevices ?? []}
            users={access?.users ?? []}
            onClose={() => setActiveDialog(null)}
            onSuccess={refreshAccessQueries}
          />
        ) : null}
      </DialogContainer>
    </>
  );
}
