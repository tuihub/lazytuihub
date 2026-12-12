import type { PluginMountContext } from '@lazytuihub/plugin-contract';
import {
  Button,
  ButtonGroup,
  Content,
  Dialog,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  Text,
  TextArea,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useMemo, useState } from 'react';
import { type CalendarApi, generateUuidV4 } from '../../api';
import { CALENDAR_COLORS, COMMON_TIME_ZONES, getLocalTimeZone } from '../../dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../../i18n';
import type { CalendarInfo } from '../../types';

interface CalendarDialogProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly calendar?: CalendarInfo;
  readonly onClose: () => void;
}

const fullWidthStyle = style({ width: 'full' });

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

export function CalendarDialog({ api, context, calendar, onClose }: CalendarDialogProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const localTz = useMemo(() => getLocalTimeZone(), []);
  const isEdit = Boolean(calendar);

  const [displayName, setDisplayName] = useState(
    calendar ? resolveCalendarDisplayName(calendar, locale) : '',
  );
  const [color, setColor] = useState(calendar?.color || CALENDAR_COLORS[0]);
  const [timeZone, setTimeZone] = useState(calendar?.timeZone || localTz);
  const [description, setDescription] = useState(calendar?.description || '');
  const [requestId] = useState(() => generateUuidV4());
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const timeZoneOptions = useMemo(() => {
    const set = new Set<string>([localTz, timeZone, ...COMMON_TIME_ZONES]);
    return [...set].filter(Boolean);
  }, [localTz, timeZone]);

  const mutation = useMutation({
    mutationFn: async () => {
      if (calendar) {
        return api.updateCalendar(calendar.name, {
          displayName: displayName.trim(),
          description: description.trim(),
          color,
          timeZone,
        });
      }
      return api.createCalendar({
        displayName: displayName.trim() || t('calendar.common.defaultPersonalName'),
        description: description.trim(),
        color,
        timeZone,
        requestId,
      });
    },
    onSuccess: async (saved) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
      ]);
      context.notify({
        tone: 'positive',
        title: isEdit
          ? t('calendar.toast.calendarUpdated')
          : t('calendar.toast.calendarCreated', {
              name: resolveCalendarDisplayName(saved, locale),
            }),
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(formatCalendarError(error, t));
    },
  });

  const submit = () => {
    setErrorMessage(null);
    mutation.mutate();
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    submit();
  };

  return (
    <Dialog size="M" isKeyboardDismissDisabled={mutation.isPending}>
      <Heading slot="title">
        {isEdit ? t('calendar.dialog.cal.editTitle') : t('calendar.dialog.cal.createTitle')}
      </Heading>
      <Content>
        <form className={formStackStyle} onSubmit={handleSubmit}>
          <TextField
            label={t('calendar.dialog.cal.nameLabel')}
            placeholder={t('calendar.dialog.cal.namePlaceholder')}
            autoFocus
            isDisabled={mutation.isPending}
            styles={fullWidthStyle}
            value={displayName}
            onChange={(val) => {
              setDisplayName(val);
              if (errorMessage) setErrorMessage(null);
            }}
          />

          <div className="lth-cal-native-field">
            <span className="lth-cal-native-label">{t('calendar.dialog.cal.colorLabel')}</span>
            <div className="lth-cal-color-palette">
              {CALENDAR_COLORS.map((hex) => (
                <button
                  key={hex}
                  type="button"
                  className={`lth-cal-color-swatch${color.toLowerCase() === hex.toLowerCase() ? ' is-selected' : ''}`}
                  style={{ backgroundColor: hex }}
                  aria-label={hex}
                  aria-pressed={color.toLowerCase() === hex.toLowerCase()}
                  onClick={() => setColor(hex)}
                />
              ))}
            </div>
          </div>

          <Picker
            label={t('calendar.dialog.cal.timeZoneLabel')}
            selectedKey={timeZone}
            isDisabled={mutation.isPending}
            styles={fullWidthStyle}
            onSelectionChange={(key) => {
              if (key) setTimeZone(String(key));
            }}
          >
            {timeZoneOptions.map((tz) => (
              <PickerItem key={tz} id={tz}>
                {tz}
              </PickerItem>
            ))}
          </Picker>

          <TextArea
            label={t('calendar.dialog.cal.descriptionLabel')}
            placeholder={t('calendar.dialog.cal.descriptionPlaceholder')}
            isDisabled={mutation.isPending}
            styles={fullWidthStyle}
            value={description}
            onChange={setDescription}
          />

          {errorMessage ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Heading>{t('calendar.dialog.cal.errorHeading')}</Heading>
              <Content>{errorMessage}</Content>
            </InlineAlert>
          ) : null}
        </form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={mutation.isPending} onPress={onClose}>
          {t('calendar.common.cancel')}
        </Button>
        <Button variant="accent" isPending={mutation.isPending} onPress={submit}>
          <Text>{isEdit ? t('calendar.common.save') : t('calendar.common.create')}</Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
