import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Text,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useMemo, useState } from 'react';
import { type CalendarApi, generateUuidV4 } from '../../api';
import { CALENDAR_COLORS, getLocalTimeZone } from '../../dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../../i18n';
import type { CalendarInfo } from '../../types';

interface SubscriptionDialogProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly onClose: () => void;
}

const fullWidthStyle = style({ width: 'full' });

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

export function SubscriptionDialog({ api, context, onClose }: SubscriptionDialogProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const localTz = useMemo(() => getLocalTimeZone(), []);

  const [subscriptionUri, setSubscriptionUri] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [color, setColor] = useState<string>(CALENDAR_COLORS[1]);
  const [requestId, setRequestId] = useState(() => generateUuidV4());
  const [createdCalendar, setCreatedCalendar] = useState<CalendarInfo | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const invalidateAll = async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
      queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
      queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
    ]);
  };

  const subscribeMutation = useMutation({
    mutationFn: async () => {
      const target =
        createdCalendar ??
        (await api.subscribeCalendar({
          subscriptionUri: subscriptionUri.trim(),
          displayName: displayName.trim(),
          color,
          timeZone: localTz,
          requestId,
        }));
      setCreatedCalendar(target);
      const refreshed = await api.refreshCalendar(target.name);
      return refreshed;
    },
    onSuccess: async (result) => {
      await invalidateAll();
      context.notify({
        tone: 'positive',
        title: t('calendar.toast.calendarRefreshed', {
          name: resolveCalendarDisplayName(result.calendar, locale),
        }),
        description: t('calendar.toast.calendarRefreshedDesc', {
          upserted: result.upsertedEventCount,
          removed: result.removedEventCount,
        }),
      });
      onClose();
    },
    onError: async (error) => {
      await invalidateAll();
      setErrorMessage(formatCalendarError(error, t));
    },
  });

  const submit = () => {
    if (!createdCalendar && !subscriptionUri.trim()) {
      setErrorMessage(t('calendar.error.invalidSubscriptionUri'));
      return;
    }
    setErrorMessage(null);
    subscribeMutation.mutate();
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    submit();
  };

  return (
    <Dialog size="M" isKeyboardDismissDisabled={subscribeMutation.isPending}>
      <Heading slot="title">{t('calendar.dialog.subscribe.title')}</Heading>
      <Content>
        <form className={formStackStyle} onSubmit={handleSubmit}>
          <Text>{t('calendar.dialog.subscribe.intro')}</Text>

          <TextField
            label={t('calendar.dialog.subscribe.urlLabel')}
            type="url"
            placeholder={t('calendar.dialog.subscribe.urlPlaceholder')}
            isRequired
            autoFocus
            isDisabled={subscribeMutation.isPending || Boolean(createdCalendar)}
            styles={fullWidthStyle}
            value={subscriptionUri}
            onChange={(val) => {
              setSubscriptionUri(val);
              setRequestId(generateUuidV4());
              if (errorMessage) setErrorMessage(null);
            }}
          />

          <TextField
            label={t('calendar.dialog.subscribe.nameLabel')}
            placeholder={t('calendar.dialog.subscribe.namePlaceholder')}
            isDisabled={subscribeMutation.isPending || Boolean(createdCalendar)}
            styles={fullWidthStyle}
            value={displayName}
            onChange={(val) => {
              setDisplayName(val);
              setRequestId(generateUuidV4());
            }}
          />

          <div className="lth-cal-native-field">
            <span className="lth-cal-native-label">
              {t('calendar.dialog.subscribe.colorLabel')}
            </span>
            <div className="lth-cal-color-palette">
              {CALENDAR_COLORS.map((hex) => (
                <button
                  key={hex}
                  type="button"
                  disabled={subscribeMutation.isPending || Boolean(createdCalendar)}
                  className={`lth-cal-color-swatch${color.toLowerCase() === hex.toLowerCase() ? ' is-selected' : ''}`}
                  style={{ backgroundColor: hex }}
                  aria-label={hex}
                  aria-pressed={color.toLowerCase() === hex.toLowerCase()}
                  onClick={() => setColor(hex)}
                />
              ))}
            </div>
          </div>

          {createdCalendar && errorMessage ? (
            <InlineAlert variant="notice" fillStyle="subtleFill">
              <Heading>{t('calendar.dialog.subscribe.errorHeading')}</Heading>
              <Content>
                {t('calendar.dialog.subscribe.refreshFailedNotice')} ({errorMessage})
              </Content>
            </InlineAlert>
          ) : errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>{t('calendar.dialog.subscribe.errorHeading')}</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={subscribeMutation.isPending} onPress={onClose}>
          {createdCalendar ? t('calendar.common.close') : t('calendar.common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={subscribeMutation.isPending}
          isDisabled={!createdCalendar && subscriptionUri.trim().length === 0}
          onPress={submit}
        >
          <Text>
            {createdCalendar
              ? t('calendar.dialog.subscribe.retryRefresh')
              : t('calendar.dialog.subscribe.submit')}
          </Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
