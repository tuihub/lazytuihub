import {
  ActionButton,
  Button,
  ButtonGroup,
  Checkbox,
  Content,
  Dialog,
  Form,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  SegmentedControl,
  SegmentedControlItem,
  Text,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation } from '@tanstack/react-query';
import { type FormEvent, useMemo, useState } from 'react';
import { useHostI18n } from '../../i18n';
import { formatHostError } from '../../services/apiClient';
import {
  addAccessUser,
  addWorkspaceSpace,
  assignDeviceOwner,
  configureAccessGrant,
  issueAccessApiKey,
} from '../../services/controlApi';
import { notifyHost } from '../../state/shellStore';
import type {
  AccessGrantMode,
  IssuedApiKeyResponse,
  ManagedUserInfo,
  SpaceInfo,
} from '../../types/api';

const dialogFormStack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  width: 'full',
});

const inlineCluster = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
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

type GrantPresetKey =
  | 'articles'
  | 'rss'
  | 'games'
  | 'games-connections'
  | 'calendar'
  | 'calendar-connections'
  | 'gallery'
  | 'gallery-origins'
  | 'audio'
  | 'audio-origins'
  | 'custom';

const GRANT_PRESETS: Record<
  Exclude<GrantPresetKey, 'custom'>,
  { pluginKey: string; collection: string }
> = {
  articles: { pluginKey: 'tuihub.articles', collection: 'articles' },
  rss: { pluginKey: 'tuihub.rss', collection: 'feeds' },
  games: { pluginKey: 'tuihub.games', collection: 'games' },
  'games-connections': { pluginKey: 'tuihub.games', collection: 'connections' },
  calendar: { pluginKey: 'tuihub.calendar', collection: 'calendars' },
  'calendar-connections': { pluginKey: 'tuihub.calendar', collection: 'connections' },
  gallery: { pluginKey: 'tuihub.gallery', collection: 'items' },
  'gallery-origins': { pluginKey: 'tuihub.gallery', collection: 'origins' },
  audio: { pluginKey: 'tuihub.audio', collection: 'works' },
  'audio-origins': { pluginKey: 'tuihub.audio', collection: 'origins' },
};

export function CreateSpaceDialog({
  accessEnabled,
  onClose,
  onCreated,
}: {
  accessEnabled: boolean;
  onClose: () => void;
  onCreated: (created: SpaceInfo) => void;
}) {
  const { locale, t } = useHostI18n();
  const [displayName, setDisplayName] = useState('');
  const [spaceId, setSpaceId] = useState('');
  const [shared, setShared] = useState(false);
  const [errorText, setErrorText] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: () => addWorkspaceSpace(displayName.trim(), spaceId.trim() || undefined, shared),
    onSuccess: (created) => {
      notifyHost({
        tone: 'positive',
        title: t('settings.spaces.createSuccess', { name: created.displayName }),
        description: created.spaceId,
      });
      onCreated(created);
      onClose();
    },
    onError: (error) => {
      setErrorText(formatHostError(error, t, t('common.requestFailed'), locale));
    },
  });

  const handleSubmit = (event?: FormEvent<HTMLFormElement>) => {
    event?.preventDefault();
    if (!displayName.trim()) {
      setErrorText(t('settings.access.missingFields'));
      return;
    }
    setErrorText(null);
    mutation.mutate();
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('settings.spaces.createDialogTitle')}</Heading>
      <Content>
        <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
          <div className={dialogFormStack}>
            {errorText ? (
              <InlineAlert variant="negative">
                <Content>{errorText}</Content>
              </InlineAlert>
            ) : null}
            <TextField
              label={t('settings.spaces.displayNameLabel')}
              placeholder={t('settings.spaces.displayNamePlaceholder')}
              isRequired
              autoFocus
              value={displayName}
              onChange={setDisplayName}
              styles={style({ width: 'full' })}
            />
            <TextField
              label={t('settings.spaces.accountIdLabel')}
              placeholder={t('settings.spaces.accountIdPlaceholder')}
              description={t('settings.spaces.accountIdDesc')}
              value={spaceId}
              onChange={setSpaceId}
              styles={style({ width: 'full' })}
            />
            {accessEnabled ? (
              <Checkbox isSelected={shared} onChange={setShared}>
                {t('settings.spaces.sharedCheckbox')}
              </Checkbox>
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
          {t('common.create')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

export function CreateUserDialog({
  onClose,
  onSuccess,
}: {
  onClose: () => void;
  onSuccess: () => void;
}) {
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

export function AssignDeviceDialog({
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

export function GrantAccessDialog({
  spaceId,
  canManageSpaceGrants,
  supportsGroups,
  ownedDevices,
  users,
  onClose,
  onSuccess,
}: {
  spaceId: string;
  canManageSpaceGrants: boolean;
  supportsGroups: boolean;
  ownedDevices: readonly string[];
  users: readonly ManagedUserInfo[];
  onClose: () => void;
  onSuccess: () => void;
}) {
  const { locale, t } = useHostI18n();
  const initialScope: 'space' | 'plugin' | 'device' | 'custom' = canManageSpaceGrants
    ? 'plugin'
    : ownedDevices.length > 0
      ? 'device'
      : 'custom';
  const [scope, setScope] = useState<'space' | 'plugin' | 'device' | 'custom'>(initialScope);
  const [subjectKind, setSubjectKind] = useState<'principal' | 'group'>('principal');
  const [denied, setDenied] = useState(false);
  const [username, setUsername] = useState(users[0]?.username ?? '');
  const [preset, setPreset] = useState<GrantPresetKey>('articles');
  const [pluginKey, setPluginKey] = useState(GRANT_PRESETS.articles.pluginKey);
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
    if (scope === 'space') {
      return `lazytuihub://${encodeURIComponent(spaceId)}`;
    }
    if (scope === 'device') {
      const dev = deviceId.trim();
      return dev ? `lazytuihub://core/devices/${encodeURIComponent(dev)}/jobs` : '';
    }
    const plug = pluginKey.trim().replace(/^lazytuihub\.plugin\./, '');
    const col = collection.trim();
    if (!plug || !col) {
      return '';
    }
    const base = `lazytuihub://${encodeURIComponent(spaceId)}/${encodeURIComponent(plug)}/${encodeURIComponent(col)}`;
    const item = itemId.trim();
    return item ? `${base}/${encodeURIComponent(item)}` : base;
  }, [spaceId, collection, customUri, deviceId, itemId, pluginKey, scope]);

  const mutation = useMutation({
    mutationFn: () =>
      configureAccessGrant(username.trim(), builtUri, mode, {
        subjectKind,
        denied,
      }),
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

            {supportsGroups ? (
              <SegmentedControl
                aria-label={t('settings.access.subjectKindLabel')}
                selectedKey={subjectKind}
                onSelectionChange={(key) => {
                  if (key === 'principal' || key === 'group') {
                    setSubjectKind(key);
                    setUsername(key === 'principal' ? (users[0]?.username ?? '') : '');
                  }
                }}
              >
                <SegmentedControlItem id="principal">
                  {t('settings.access.subjectKindPrincipal')}
                </SegmentedControlItem>
                <SegmentedControlItem id="group">
                  {t('settings.access.subjectKindGroup')}
                </SegmentedControlItem>
              </SegmentedControl>
            ) : null}

            {subjectKind === 'principal' && users.length > 0 ? (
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
                label={
                  subjectKind === 'group'
                    ? t('settings.access.targetGroupLabel')
                    : t('settings.access.targetUsernameLabel')
                }
                placeholder={
                  subjectKind === 'group'
                    ? t('settings.access.targetGroupPlaceholder')
                    : t('settings.access.targetUsernamePlaceholder')
                }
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
                if (key === 'space' || key === 'plugin' || key === 'device' || key === 'custom') {
                  setScope(key);
                }
              }}
            >
              <SegmentedControlItem id="space" isDisabled={!canManageSpaceGrants}>
                {t('settings.access.grantScopeSpace')}
              </SegmentedControlItem>
              <SegmentedControlItem id="plugin" isDisabled={!canManageSpaceGrants}>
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
                      setPluginKey(GRANT_PRESETS[next].pluginKey);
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
                  <PickerItem id="gallery" textValue={t('settings.access.presetGallery')}>
                    {t('settings.access.presetGallery')}
                  </PickerItem>
                  <PickerItem
                    id="gallery-origins"
                    textValue={t('settings.access.presetGalleryOrigins')}
                  >
                    {t('settings.access.presetGalleryOrigins')}
                  </PickerItem>
                  <PickerItem id="audio" textValue={t('settings.access.presetAudio')}>
                    {t('settings.access.presetAudio')}
                  </PickerItem>
                  <PickerItem
                    id="audio-origins"
                    textValue={t('settings.access.presetAudioOrigins')}
                  >
                    {t('settings.access.presetAudioOrigins')}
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
                      value={pluginKey}
                      onChange={setPluginKey}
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
              aria-label={t('settings.access.grantEffectLabel')}
              selectedKey={denied ? 'deny' : 'allow'}
              onSelectionChange={(key) => setDenied(key === 'deny')}
            >
              <SegmentedControlItem id="allow">
                {t('settings.access.grantEffectAllow')}
              </SegmentedControlItem>
              <SegmentedControlItem id="deny">
                {t('settings.access.grantEffectDeny')}
              </SegmentedControlItem>
            </SegmentedControl>

            <SegmentedControl
              aria-label={t('settings.access.grantModeLabel')}
              selectedKey={mode}
              onSelectionChange={(key) => {
                if (key === 'read' || key === 'write' || key === 'read-write' || key === 'all') {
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
              <SegmentedControlItem id="all">
                {t('settings.access.grantModeAll')}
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

export function IssueApiKeyDialog({
  spaces,
  onClose,
  onIssued,
}: {
  spaces: readonly SpaceInfo[];
  onClose: () => void;
  onIssued: (issued: IssuedApiKeyResponse) => void;
}) {
  const { locale, t } = useHostI18n();
  const [displayName, setDisplayName] = useState('');
  const [maxMode, setMaxMode] = useState<Exclude<AccessGrantMode, 'none'>>('read');
  const [scopedSpace, setScopedSpace] = useState<string>('');
  const [errorText, setErrorText] = useState<string | null>(null);

  const mutation = useMutation({
    mutationFn: () =>
      issueAccessApiKey(displayName.trim(), maxMode, scopedSpace.trim() || undefined),
    onSuccess: (issued) => {
      notifyHost({
        tone: 'positive',
        title: t('settings.apiKeys.issuedSuccess', { name: issued.apiKey.displayName }),
      });
      onIssued(issued);
      onClose();
    },
    onError: (error) => {
      setErrorText(formatHostError(error, t, t('common.requestFailed'), locale));
    },
  });

  const handleSubmit = (event?: FormEvent<HTMLFormElement>) => {
    event?.preventDefault();
    if (!displayName.trim()) {
      setErrorText(t('settings.access.missingFields'));
      return;
    }
    setErrorText(null);
    mutation.mutate();
  };

  return (
    <Dialog size="M">
      <Heading slot="title">{t('settings.apiKeys.issueDialogTitle')}</Heading>
      <Content>
        <Form onSubmit={handleSubmit} styles={style({ width: 'full' })}>
          <div className={dialogFormStack}>
            {errorText ? (
              <InlineAlert variant="negative">
                <Content>{errorText}</Content>
              </InlineAlert>
            ) : null}
            <TextField
              label={t('settings.apiKeys.nameLabel')}
              placeholder={t('settings.apiKeys.namePlaceholder')}
              isRequired
              autoFocus
              value={displayName}
              onChange={setDisplayName}
              styles={style({ width: 'full' })}
            />
            <SegmentedControl
              aria-label={t('settings.apiKeys.maxModeLabel')}
              selectedKey={maxMode}
              onSelectionChange={(key) => {
                if (key === 'read' || key === 'read-write' || key === 'all') {
                  setMaxMode(key);
                }
              }}
            >
              <SegmentedControlItem id="read">
                {t('settings.access.grantModeRead')}
              </SegmentedControlItem>
              <SegmentedControlItem id="read-write">
                {t('settings.access.grantModeReadWrite')}
              </SegmentedControlItem>
              <SegmentedControlItem id="all">
                {t('settings.access.grantModeAll')}
              </SegmentedControlItem>
            </SegmentedControl>
            <Picker
              label={t('settings.apiKeys.scopedAccountLabel')}
              selectedKey={scopedSpace || '__all__'}
              onSelectionChange={(key) => {
                if (typeof key === 'string') {
                  setScopedSpace(key === '__all__' ? '' : key);
                }
              }}
              styles={style({ width: 'full' })}
            >
              <PickerItem id="__all__" textValue={t('settings.apiKeys.allSpaces')}>
                {t('settings.apiKeys.allSpaces')}
              </PickerItem>
              {spaces.map((space) => (
                <PickerItem key={space.spaceId} id={space.spaceId} textValue={space.displayName}>
                  {space.displayName} ({space.spaceId})
                </PickerItem>
              ))}
            </Picker>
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
