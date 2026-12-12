import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Button,
  ButtonGroup,
  Checkbox,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  Text,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useState } from 'react';
import type { CalendarApi } from '../../api';
import { formatCalendarError, useCalendarI18n } from '../../i18n';
import type { CalDavAuthMode, CalDavConnectionInfo } from '../../types';

const fullWidthStyle = style({ width: 'full' });

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

interface ConnectCalDavDialogProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly onClose: () => void;
}

export function ConnectCalDavDialog({ api, context, onClose }: ConnectCalDavDialogProps) {
  const { t } = useCalendarI18n();
  const queryClient = useQueryClient();

  const [serverUri, setServerUri] = useState('');
  const [authMode, setAuthMode] = useState<CalDavAuthMode>('CAL_DAV_AUTH_MODE_BASIC');
  const [username, setUsername] = useState('');
  const [secret, setSecret] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const connectMutation = useMutation({
    mutationFn: () =>
      api.connectCalDavAccount({
        serverUri: serverUri.trim(),
        authMode,
        username: authMode === 'CAL_DAV_AUTH_MODE_BASIC' ? username.trim() : '',
        secret,
        displayName: displayName.trim(),
      }),
    onSuccess: async (result) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-connections'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
      ]);
      context.notify({
        tone: 'positive',
        title: t('calendar.toast.calDavConnected', {
          name: result.connection.displayName || result.connection.serverUri,
        }),
        description: t('calendar.toast.calDavConnectedDesc', {
          count: result.calendars.length,
        }),
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(formatCalendarError(error, t));
    },
  });

  const submit = () => {
    const trimmedUri = serverUri.trim();
    if (!trimmedUri || !/^https?:\/\//i.test(trimmedUri)) {
      setErrorMessage(t('calendar.dialog.caldav.missingUrl'));
      return;
    }
    if (!secret.trim()) {
      setErrorMessage(t('calendar.dialog.caldav.missingSecret'));
      return;
    }
    setErrorMessage(null);
    connectMutation.mutate();
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    submit();
  };

  return (
    <Dialog size="M" isKeyboardDismissDisabled={connectMutation.isPending}>
      <Heading slot="title">{t('calendar.dialog.caldav.title')}</Heading>
      <Content>
        <form className={formStackStyle} onSubmit={handleSubmit}>
          <Text>{t('calendar.dialog.caldav.intro')}</Text>

          <TextField
            label={t('calendar.dialog.caldav.serverUrlLabel')}
            type="url"
            placeholder={t('calendar.dialog.caldav.serverUrlPlaceholder')}
            isRequired
            autoFocus
            isDisabled={connectMutation.isPending}
            styles={fullWidthStyle}
            value={serverUri}
            onChange={(val) => {
              setServerUri(val);
              if (errorMessage) setErrorMessage(null);
            }}
          />

          <Picker
            label={t('calendar.dialog.caldav.authModeLabel')}
            selectedKey={authMode}
            isDisabled={connectMutation.isPending}
            styles={fullWidthStyle}
            onSelectionChange={(key) => {
              if (key) {
                setAuthMode(String(key) as CalDavAuthMode);
                if (errorMessage) setErrorMessage(null);
              }
            }}
          >
            <PickerItem id="CAL_DAV_AUTH_MODE_BASIC">
              {t('calendar.dialog.caldav.authBasic')}
            </PickerItem>
            <PickerItem id="CAL_DAV_AUTH_MODE_BEARER">
              {t('calendar.dialog.caldav.authBearer')}
            </PickerItem>
          </Picker>

          {authMode === 'CAL_DAV_AUTH_MODE_BASIC' ? (
            <TextField
              label={t('calendar.dialog.caldav.usernameLabel')}
              placeholder={t('calendar.dialog.caldav.usernamePlaceholder')}
              autoComplete="username"
              isDisabled={connectMutation.isPending}
              styles={fullWidthStyle}
              value={username}
              onChange={setUsername}
            />
          ) : null}

          <TextField
            label={
              authMode === 'CAL_DAV_AUTH_MODE_BEARER'
                ? t('calendar.dialog.caldav.secretTokenLabel')
                : t('calendar.dialog.caldav.secretPasswordLabel')
            }
            type="password"
            autoComplete="off"
            isRequired
            isDisabled={connectMutation.isPending}
            styles={fullWidthStyle}
            value={secret}
            onChange={(val) => {
              setSecret(val);
              if (errorMessage) setErrorMessage(null);
            }}
          />

          <TextField
            label={t('calendar.dialog.caldav.displayNameLabel')}
            placeholder={t('calendar.dialog.caldav.displayNamePlaceholder')}
            isDisabled={connectMutation.isPending}
            styles={fullWidthStyle}
            value={displayName}
            onChange={setDisplayName}
          />

          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>{t('calendar.dialog.caldav.errorHeading')}</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={connectMutation.isPending} onPress={onClose}>
          {t('calendar.common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={connectMutation.isPending}
          isDisabled={serverUri.trim().length === 0 || secret.trim().length === 0}
          onPress={submit}
        >
          <Text>
            {connectMutation.isPending
              ? t('calendar.dialog.caldav.connecting')
              : t('calendar.dialog.caldav.submit')}
          </Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

interface DisconnectCalDavDialogProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly connection: CalDavConnectionInfo;
  readonly onClose: () => void;
}

export function DisconnectCalDavDialog({
  api,
  context,
  connection,
  onClose,
}: DisconnectCalDavDialogProps) {
  const { t } = useCalendarI18n();
  const queryClient = useQueryClient();

  const [deleteCalendars, setDeleteCalendars] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const disconnectMutation = useMutation({
    mutationFn: () => api.disconnectCalDavConnection(connection.name, deleteCalendars),
    onSuccess: async (result) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-connections'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
      ]);
      context.notify({
        tone: 'info',
        title: t('calendar.toast.calDavDisconnected'),
        description: deleteCalendars
          ? t('calendar.toast.calDavDisconnectedDelete', {
              count: result.deletedCalendarCount,
            })
          : t('calendar.toast.calDavDisconnectedKeep', {
              count: result.preservedCalendarCount,
            }),
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(formatCalendarError(error, t));
    },
  });

  return (
    <Dialog size="S" isKeyboardDismissDisabled={disconnectMutation.isPending}>
      <Heading slot="title">
        {t('calendar.dialog.disconnectCaldav.title', {
          name: connection.displayName || connection.serverUri,
        })}
      </Heading>
      <Content>
        <div className={formStackStyle}>
          <Text>{t('calendar.dialog.disconnectCaldav.body')}</Text>
          <Checkbox
            isSelected={deleteCalendars}
            isDisabled={disconnectMutation.isPending}
            onChange={setDeleteCalendars}
          >
            {t('calendar.dialog.disconnectCaldav.deleteCalendarsLabel')}
          </Checkbox>
          <p className="lth-cal-dialog-hint">{t('calendar.dialog.disconnectCaldav.keepHint')}</p>
          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>{t('calendar.dialog.disconnectCaldav.errorHeading')}</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </div>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={disconnectMutation.isPending} onPress={onClose}>
          {t('calendar.common.cancel')}
        </Button>
        <Button
          variant="negative"
          isPending={disconnectMutation.isPending}
          onPress={() => disconnectMutation.mutate()}
        >
          <Text>{t('calendar.dialog.disconnectCaldav.confirm')}</Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
