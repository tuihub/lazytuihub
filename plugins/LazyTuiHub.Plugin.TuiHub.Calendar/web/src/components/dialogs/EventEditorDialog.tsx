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
  ProgressCircle,
  Switch,
  Text,
  TextArea,
  TextField,
} from '@react-spectrum/s2';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { type FormEvent, useEffect, useMemo, useState } from 'react';
import { type CalendarApi, generateUuidV4 } from '../../api';
import {
  addDaysToKey,
  COMMON_TIME_ZONES,
  civilToKey,
  combineLocalDateAndTimeToIso,
  detectRecurrencePreset,
  getLocalTimeZone,
  keyToCivil,
  type RecurrencePreset,
  rruleForPreset,
  todayDateKey,
  toLocalDateInputValue,
  toLocalTimeInputValue,
} from '../../dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../../i18n';
import type {
  CalendarEventDetail,
  CalendarEventWriteInput,
  CalendarInfo,
  EventConfirmation,
  EventImportance,
  EventSemanticKind,
} from '../../types';

interface EventEditorDialogProps {
  readonly api: CalendarApi;
  readonly context: PluginMountContext;
  readonly mode: 'create' | 'edit';
  readonly eventName?: string;
  readonly initialDateKey?: string;
  readonly initialHour?: number;
  readonly defaultCalendarName?: string;
  readonly calendars: readonly CalendarInfo[];
  readonly onClose: () => void;
}

const fullWidthStyle = style({ width: 'full' });

const formStackStyle = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
});

function formatHourTime(hour: number): string {
  return `${String(Math.max(0, Math.min(23, hour))).padStart(2, '0')}:00`;
}

export function EventEditorDialog({
  api,
  context,
  mode,
  eventName,
  initialDateKey,
  initialHour,
  defaultCalendarName,
  calendars,
  onClose,
}: EventEditorDialogProps) {
  const { locale, t } = useCalendarI18n();
  const queryClient = useQueryClient();
  const localTz = useMemo(() => getLocalTimeZone(), []);
  const writableCalendars = useMemo(
    () => calendars.filter((cal) => cal.canEditEvents),
    [calendars],
  );

  const eventQuery = useQuery({
    queryKey: ['calendar-event', eventName ?? ''],
    queryFn: ({ signal }) => api.getEvent(eventName ?? '', signal),
    enabled: mode === 'edit' && Boolean(eventName),
  });

  const baseDate = initialDateKey || todayDateKey();
  const startHour = initialHour !== undefined ? initialHour : 9;
  const endHour = Math.min(23, startHour + 1);

  const [initializedFor, setInitializedFor] = useState<string>(mode === 'create' ? 'create' : '');
  const [calendarName, setCalendarName] = useState<string>(() => {
    if (defaultCalendarName && writableCalendars.some((c) => c.name === defaultCalendarName)) {
      return defaultCalendarName;
    }
    return writableCalendars[0]?.name ?? '';
  });
  const [summary, setSummary] = useState('');
  const [semanticKind, setSemanticKind] = useState<EventSemanticKind>('SCHEDULE');
  const [importance, setImportance] = useState<EventImportance>('NORMAL');
  const [confirmation, setConfirmation] = useState<EventConfirmation>('CONFIRMED');
  const [allDay, setAllDay] = useState(false);
  const [startDate, setStartDate] = useState(baseDate);
  const [endDate, setEndDate] = useState(baseDate);
  const [startTime, setStartTime] = useState(formatHourTime(startHour));
  const [endTime, setEndTime] = useState(startHour >= 23 ? '23:59' : formatHourTime(endHour));
  const [timeZone, setTimeZone] = useState(localTz);
  const [recurrencePreset, setRecurrencePreset] = useState<RecurrencePreset>('none');
  const [customRrule, setCustomRrule] = useState('');
  const [location, setLocation] = useState('');
  const [uri, setUri] = useState('');
  const [categoriesText, setCategoriesText] = useState('');
  const [badge, setBadge] = useState('');
  const [description, setDescription] = useState('');
  const [requestId] = useState(() => generateUuidV4());
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  useEffect(() => {
    if (mode !== 'edit' || !eventQuery.data || initializedFor === eventQuery.data.name) {
      return;
    }
    const ev: CalendarEventDetail = eventQuery.data;
    setCalendarName(ev.calendarName);
    setSummary(ev.summary);
    setSemanticKind(ev.semanticKind);
    setImportance(ev.importance);
    setConfirmation(ev.confirmation);
    setAllDay(ev.allDay);
    if (ev.allDay && ev.startDate) {
      const startKey = civilToKey(ev.startDate);
      const rawEndKey = ev.endDate ? civilToKey(ev.endDate) : addDaysToKey(startKey, 1);
      const inclusiveEnd = rawEndKey > startKey ? addDaysToKey(rawEndKey, -1) : startKey;
      setStartDate(startKey);
      setEndDate(inclusiveEnd);
    } else {
      setStartDate(toLocalDateInputValue(ev.startTime, baseDate));
      setEndDate(toLocalDateInputValue(ev.endTime ?? ev.startTime, baseDate));
      setStartTime(toLocalTimeInputValue(ev.startTime, '09:00'));
      setEndTime(toLocalTimeInputValue(ev.endTime ?? ev.startTime, '10:00'));
    }
    setTimeZone(ev.timeZone || localTz);
    const preset = detectRecurrencePreset(ev.recurrenceRule);
    setRecurrencePreset(preset);
    setCustomRrule(preset === 'custom' ? ev.recurrenceRule : '');
    setLocation(ev.location);
    setUri(ev.uri);
    setCategoriesText(ev.categories.join(', '));
    setBadge(ev.badge);
    setDescription(ev.description);
    setInitializedFor(ev.name);
  }, [mode, eventQuery.data, initializedFor, baseDate, localTz]);

  const timeZoneOptions = useMemo(() => {
    const set = new Set<string>([localTz, timeZone, ...COMMON_TIME_ZONES]);
    return [...set].filter(Boolean);
  }, [localTz, timeZone]);

  const saveMutation = useMutation({
    mutationFn: async (payload: CalendarEventWriteInput) => {
      if (mode === 'edit' && eventName) {
        return api.updateEvent(eventName, payload);
      }
      let targetCal = calendarName;
      if (!targetCal) {
        const createdCal = await api.createCalendar({
          displayName: t('calendar.common.defaultPersonalName'),
          color: '#2563eb',
          timeZone: localTz,
          requestId: generateUuidV4(),
        });
        targetCal = createdCal.name;
      }
      return api.createEvent(targetCal, payload, requestId);
    },
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-chronicle'] }),
        ...(eventName
          ? [queryClient.invalidateQueries({ queryKey: ['calendar-event', eventName] })]
          : []),
      ]);
      context.notify({
        tone: 'positive',
        title:
          mode === 'edit' ? t('calendar.toast.eventUpdated') : t('calendar.toast.eventCreated'),
      });
      onClose();
    },
    onError: (error) => {
      setErrorMessage(formatCalendarError(error, t));
    },
  });

  const submit = () => {
    const trimmedSummary = summary.trim();
    if (!trimmedSummary) {
      setErrorMessage(t('calendar.dialog.event.missingSummary'));
      return;
    }

    const categories = categoriesText
      .split(',')
      .map((item) => item.trim())
      .filter(Boolean);

    const recurrenceRule = rruleForPreset(recurrencePreset, customRrule);

    let writeInput: CalendarEventWriteInput;
    if (allDay) {
      const normalizedEnd = endDate.localeCompare(startDate) < 0 ? startDate : endDate;
      const exclusiveEnd = addDaysToKey(normalizedEnd, 1);
      writeInput = {
        summary: trimmedSummary,
        description: description.trim(),
        location: location.trim(),
        uri: uri.trim(),
        allDay: true,
        startDate: keyToCivil(startDate),
        endDate: keyToCivil(exclusiveEnd),
        timeZone,
        recurrenceRule,
        confirmation,
        categories,
        semanticKind,
        importance,
        badge: badge.trim(),
      };
    } else {
      const startIso = combineLocalDateAndTimeToIso(startDate, startTime);
      const endIso = combineLocalDateAndTimeToIso(endDate, endTime);
      if (new Date(endIso).getTime() < new Date(startIso).getTime()) {
        setErrorMessage(t('calendar.dialog.event.invalidRange'));
        return;
      }
      writeInput = {
        summary: trimmedSummary,
        description: description.trim(),
        location: location.trim(),
        uri: uri.trim(),
        allDay: false,
        startTime: startIso,
        endTime: endIso,
        timeZone,
        recurrenceRule,
        confirmation,
        categories,
        semanticKind,
        importance,
        badge: badge.trim(),
      };
    }

    setErrorMessage(null);
    saveMutation.mutate(writeInput);
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    submit();
  };

  const isLoadingEdit = mode === 'edit' && eventQuery.isLoading;

  return (
    <Dialog size="L" isKeyboardDismissDisabled={saveMutation.isPending}>
      <Heading slot="title">
        {mode === 'edit'
          ? t('calendar.dialog.event.editTitle')
          : t('calendar.dialog.event.createTitle')}
      </Heading>
      <Content>
        {isLoadingEdit ? (
          <div className="lth-cal-inspector-loading">
            <ProgressCircle
              size="S"
              isIndeterminate
              aria-label={t('calendar.inspector.loadingEvent')}
            />
            <span>{t('calendar.inspector.loadingEvent')}</span>
          </div>
        ) : (
          <form className={formStackStyle} onSubmit={handleSubmit}>
            <TextField
              label={t('calendar.dialog.event.summaryLabel')}
              placeholder={t('calendar.dialog.event.summaryPlaceholder')}
              isRequired
              autoFocus
              isDisabled={saveMutation.isPending}
              styles={fullWidthStyle}
              value={summary}
              onChange={(val) => {
                setSummary(val);
                if (errorMessage) setErrorMessage(null);
              }}
            />

            {mode === 'create' ? (
              writableCalendars.length > 0 ? (
                <Picker
                  label={t('calendar.dialog.event.calendarLabel')}
                  selectedKey={calendarName}
                  isDisabled={saveMutation.isPending}
                  styles={fullWidthStyle}
                  onSelectionChange={(key) => {
                    if (key) setCalendarName(String(key));
                  }}
                >
                  {writableCalendars.map((cal) => (
                    <PickerItem key={cal.name} id={cal.name}>
                      {resolveCalendarDisplayName(cal, locale)}
                    </PickerItem>
                  ))}
                </Picker>
              ) : (
                <p className="lth-cal-dialog-hint">
                  {t('calendar.dialog.event.calendarAutoHint', {
                    name: t('calendar.common.defaultPersonalName'),
                  })}
                </p>
              )
            ) : null}

            <div className="lth-cal-form-grid-3">
              <Picker
                label={t('calendar.dialog.event.kindLabel')}
                selectedKey={semanticKind}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                onSelectionChange={(key) => {
                  if (key) setSemanticKind(String(key) as EventSemanticKind);
                }}
              >
                <PickerItem id="SCHEDULE">{t('calendar.semantic.SCHEDULE')}</PickerItem>
                <PickerItem id="RECORD">{t('calendar.semantic.RECORD')}</PickerItem>
                <PickerItem id="MILESTONE">{t('calendar.semantic.MILESTONE')}</PickerItem>
              </Picker>

              <Picker
                label={t('calendar.dialog.event.importanceLabel')}
                selectedKey={importance}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                onSelectionChange={(key) => {
                  if (key) setImportance(String(key) as EventImportance);
                }}
              >
                <PickerItem id="EVENT_IMPORTANCE_UNSPECIFIED">
                  {t('calendar.importance.EVENT_IMPORTANCE_UNSPECIFIED')}
                </PickerItem>
                <PickerItem id="LOW">{t('calendar.importance.LOW')}</PickerItem>
                <PickerItem id="NORMAL">{t('calendar.importance.NORMAL')}</PickerItem>
                <PickerItem id="HIGH">{t('calendar.importance.HIGH')}</PickerItem>
                <PickerItem id="LANDMARK">{t('calendar.importance.LANDMARK')}</PickerItem>
              </Picker>

              <Picker
                label={t('calendar.dialog.event.confirmationLabel')}
                selectedKey={confirmation}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                onSelectionChange={(key) => {
                  if (key) setConfirmation(String(key) as EventConfirmation);
                }}
              >
                <PickerItem id="CONFIRMED">{t('calendar.confirmation.CONFIRMED')}</PickerItem>
                <PickerItem id="TENTATIVE">{t('calendar.confirmation.TENTATIVE')}</PickerItem>
                <PickerItem id="CANCELLED">{t('calendar.confirmation.CANCELLED')}</PickerItem>
              </Picker>
            </div>

            <Switch isSelected={allDay} isDisabled={saveMutation.isPending} onChange={setAllDay}>
              {t('calendar.dialog.event.allDayLabel')}
            </Switch>

            <div className="lth-cal-form-grid-2">
              <label className="lth-cal-native-field">
                <span className="lth-cal-native-label">
                  {t('calendar.dialog.event.startDateLabel')}
                </span>
                <input
                  type="date"
                  className="lth-cal-native-input"
                  value={startDate}
                  disabled={saveMutation.isPending}
                  onChange={(e) => {
                    const next = e.target.value;
                    setStartDate(next);
                    if (next > endDate) {
                      setEndDate(next);
                    }
                  }}
                />
              </label>

              {!allDay ? (
                <label className="lth-cal-native-field">
                  <span className="lth-cal-native-label">
                    {t('calendar.dialog.event.startTimeLabel')}
                  </span>
                  <input
                    type="time"
                    className="lth-cal-native-input"
                    value={startTime}
                    disabled={saveMutation.isPending}
                    onChange={(e) => setStartTime(e.target.value)}
                  />
                </label>
              ) : null}

              <label className="lth-cal-native-field">
                <span className="lth-cal-native-label">
                  {t('calendar.dialog.event.endDateLabel')}
                </span>
                <input
                  type="date"
                  className="lth-cal-native-input"
                  value={endDate}
                  disabled={saveMutation.isPending}
                  onChange={(e) => setEndDate(e.target.value)}
                />
              </label>

              {!allDay ? (
                <label className="lth-cal-native-field">
                  <span className="lth-cal-native-label">
                    {t('calendar.dialog.event.endTimeLabel')}
                  </span>
                  <input
                    type="time"
                    className="lth-cal-native-input"
                    value={endTime}
                    disabled={saveMutation.isPending}
                    onChange={(e) => setEndTime(e.target.value)}
                  />
                </label>
              ) : null}
            </div>

            <div className="lth-cal-form-grid-2">
              <Picker
                label={t('calendar.dialog.event.timeZoneLabel')}
                selectedKey={timeZone}
                isDisabled={saveMutation.isPending}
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

              <Picker
                label={t('calendar.dialog.event.recurrenceLabel')}
                selectedKey={recurrencePreset}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                onSelectionChange={(key) => {
                  if (key) setRecurrencePreset(String(key) as RecurrencePreset);
                }}
              >
                <PickerItem id="none">{t('calendar.dialog.event.recurrenceNone')}</PickerItem>
                <PickerItem id="daily">{t('calendar.dialog.event.recurrenceDaily')}</PickerItem>
                <PickerItem id="weekly">{t('calendar.dialog.event.recurrenceWeekly')}</PickerItem>
                <PickerItem id="monthly">{t('calendar.dialog.event.recurrenceMonthly')}</PickerItem>
                <PickerItem id="yearly">{t('calendar.dialog.event.recurrenceYearly')}</PickerItem>
                <PickerItem id="custom">{t('calendar.dialog.event.recurrenceCustom')}</PickerItem>
              </Picker>
            </div>

            {recurrencePreset === 'custom' ? (
              <TextField
                label={t('calendar.dialog.event.customRruleLabel')}
                placeholder={t('calendar.dialog.event.customRrulePlaceholder')}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                value={customRrule}
                onChange={setCustomRrule}
              />
            ) : null}

            <div className="lth-cal-form-grid-2">
              <TextField
                label={t('calendar.dialog.event.locationLabel')}
                placeholder={t('calendar.dialog.event.locationPlaceholder')}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                value={location}
                onChange={setLocation}
              />
              <TextField
                label={t('calendar.dialog.event.uriLabel')}
                type="url"
                placeholder={t('calendar.dialog.event.uriPlaceholder')}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                value={uri}
                onChange={setUri}
              />
            </div>

            <div className="lth-cal-form-grid-2">
              <TextField
                label={t('calendar.dialog.event.categoriesLabel')}
                placeholder={t('calendar.dialog.event.categoriesPlaceholder')}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                value={categoriesText}
                onChange={setCategoriesText}
              />
              <TextField
                label={t('calendar.dialog.event.badgeLabel')}
                placeholder={t('calendar.dialog.event.badgePlaceholder')}
                isDisabled={saveMutation.isPending}
                styles={fullWidthStyle}
                value={badge}
                onChange={setBadge}
              />
            </div>

            <TextArea
              label={t('calendar.dialog.event.descriptionLabel')}
              placeholder={t('calendar.dialog.event.descriptionPlaceholder')}
              isDisabled={saveMutation.isPending}
              styles={fullWidthStyle}
              value={description}
              onChange={setDescription}
            />

            {errorMessage ? (
              <InlineAlert variant="negative" fillStyle="subtleFill">
                <Heading>{t('calendar.dialog.event.errorHeading')}</Heading>
                <Content>{errorMessage}</Content>
              </InlineAlert>
            ) : null}
          </form>
        )}
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={saveMutation.isPending} onPress={onClose}>
          {t('calendar.common.cancel')}
        </Button>
        <Button
          variant="accent"
          isPending={saveMutation.isPending}
          isDisabled={isLoadingEdit || summary.trim().length === 0}
          onPress={submit}
        >
          <Text>{mode === 'edit' ? t('calendar.common.save') : t('calendar.common.create')}</Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
