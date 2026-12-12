import {
  type CalendarDateTime,
  fromDate,
  parseDate,
  Time,
  toCalendarDate,
  toCalendarDateTime,
  toTime,
} from '@internationalized/date';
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
import CheckmarkIcon from '@react-spectrum/s2/icons/Checkmark';
import ClockIcon from '@react-spectrum/s2/icons/Clock';
import LocationIcon from '@react-spectrum/s2/icons/Location';
import NoteIcon from '@react-spectrum/s2/icons/StickyNote';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useState } from 'react';
import { type CalendarApi, generateUuidV4 } from '../../api';
import {
  CALENDAR_COLORS,
  COMMON_TIME_ZONES,
  civilToKey,
  dateToKey,
  detectRecurrencePreset,
  getLocalTimeZone,
  keyToCivil,
  type RecurrencePreset,
  rruleForPreset,
  todayDateKey,
} from '../../dateUtils';
import { formatCalendarError, resolveCalendarDisplayName, useCalendarI18n } from '../../i18n';
import { useCalendarStore } from '../../store';
import type {
  CalendarEventDetail,
  CalendarEventWriteInput,
  CalendarInfo,
  EventConfirmation,
} from '../../types';
import { DateFieldPicker, formatCompoundDuration, TimeSlotPicker } from './TimeSlotPicker';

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

interface ScheduleRowProps {
  readonly value: CalendarDateTime;
  readonly onChange: (value: CalendarDateTime) => void;
  readonly allDay: boolean;
  readonly disabled: boolean;
  readonly isInvalid?: boolean;
  readonly start: boolean;
  readonly referenceStart?: CalendarDateTime;
  readonly onSelectDurationMinutes?: (minutes: number) => void;
}

function ScheduleRow({
  value,
  onChange,
  allDay,
  disabled,
  isInvalid = false,
  start,
  referenceStart,
  onSelectDurationMinutes,
}: ScheduleRowProps) {
  const { t } = useCalendarI18n();
  const size = useCalendarStore((s) => (s.layoutMode === 'mobile' ? 'S' : 'M'));
  const dateLabel = start
    ? t('calendar.dialog.event.startDateLabel')
    : t('calendar.dialog.event.endDateLabel');
  const timeLabel = start
    ? t('calendar.dialog.event.startTimeLabel')
    : t('calendar.dialog.event.endTimeLabel');
  const currentDate = toCalendarDate(value);
  const currentTime = toTime(value);

  return (
    <div className={`lth-cal-range-row${allDay ? ' is-all-day' : ''}`}>
      <span className="lth-cal-range-label">
        {start ? t('calendar.dialog.event.from') : t('calendar.dialog.event.to')}
      </span>
      <DateFieldPicker
        size={size}
        label={dateLabel}
        disabled={disabled}
        isInvalid={isInvalid}
        value={currentDate}
        onChange={(date) => onChange(toCalendarDateTime(date, currentTime))}
      />
      {!allDay ? (
        <TimeSlotPicker
          size={size}
          label={timeLabel}
          disabled={disabled}
          isInvalid={isInvalid}
          value={currentTime}
          currentDate={currentDate}
          referenceStart={referenceStart}
          onChange={(nextTime) => onChange(toCalendarDateTime(currentDate, nextTime))}
          onSelectDurationMinutes={onSelectDurationMinutes}
        />
      ) : null}
    </div>
  );
}

export function EventEditorDialog(props: EventEditorDialogProps) {
  const { t } = useCalendarI18n();
  const { eventName, api, mode, onClose } = props;
  const event = useQuery({
    queryKey: ['calendar-event', eventName ?? ''],
    queryFn: ({ signal }) => api.getEvent(eventName ?? '', signal),
    enabled: mode === 'edit' && Boolean(eventName),
  });

  if (mode === 'edit' && !event.data) {
    return (
      <Dialog size="M">
        <Heading slot="title">{t('calendar.dialog.event.editTitle')}</Heading>
        <Content>
          {event.error ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Content>{formatCalendarError(event.error, t)}</Content>
            </InlineAlert>
          ) : (
            <ProgressCircle
              size="S"
              isIndeterminate
              aria-label={t('calendar.inspector.loadingEvent')}
            />
          )}
        </Content>
        <ButtonGroup>
          <Button variant="secondary" onPress={onClose}>
            {t('calendar.common.cancel')}
          </Button>
        </ButtonGroup>
      </Dialog>
    );
  }

  return <EventForm {...props} initial={event.data} />;
}

function initialRange(
  event: CalendarEventDetail | undefined,
  zone: string,
  day: string,
  hour: number,
) {
  if (event?.allDay && event.startDate) {
    const start = toCalendarDateTime(parseDate(civilToKey(event.startDate)), new Time(9));
    const last = event.endDate
      ? parseDate(civilToKey(event.endDate)).subtract({ days: 1 })
      : toCalendarDate(start);
    return { start, end: toCalendarDateTime(last, new Time(10)) };
  }
  const start = event?.startTime
    ? toCalendarDateTime(fromDate(new Date(event.startTime), zone))
    : toCalendarDateTime(parseDate(day), new Time(hour));
  const end = event?.endTime
    ? toCalendarDateTime(fromDate(new Date(event.endTime), zone))
    : start.add({ hours: 1 });
  return { start, end };
}

function EventForm({
  api,
  context,
  mode,
  eventName,
  initialDateKey,
  initialHour,
  defaultCalendarName,
  calendars,
  onClose,
  initial,
}: EventEditorDialogProps & { readonly initial?: CalendarEventDetail }) {
  const { locale, t } = useCalendarI18n();
  const formId = useId();
  const queryClient = useQueryClient();
  const selectDate = useCalendarStore((s) => s.selectDate);
  const localTz = getLocalTimeZone();
  const writableCalendars = calendars.filter((cal) => cal.canEditEvents);

  const [calendarName, setCalendarName] = useState(
    initial?.calendarName ??
      writableCalendars.find((c) => c.name === defaultCalendarName)?.name ??
      writableCalendars[0]?.name ??
      '',
  );
  const calendar = calendars.find((c) => c.name === calendarName);
  const [summary, setSummary] = useState(initial?.summary ?? '');
  const [confirmation, setConfirmation] = useState<EventConfirmation>(
    initial?.confirmation ?? 'CONFIRMED',
  );
  const [priority, setPriority] = useState(initial?.priority ?? 0);
  const [allDay, setAllDay] = useState(initial?.allDay ?? false);
  const [approximate, setApproximate] = useState(initial?.approximate ?? false);
  const [timeZone, setTimeZone] = useState(initial?.timeZone || localTz);
  const [{ start, end }, setRange] = useState(() =>
    initialRange(initial, timeZone, initialDateKey ?? todayDateKey(), initialHour ?? 9),
  );
  const [recurrencePreset, setRecurrencePreset] = useState<RecurrencePreset>(() =>
    detectRecurrencePreset(initial?.recurrenceRule ?? ''),
  );
  const [customRrule, setCustomRrule] = useState(
    recurrencePreset === 'custom' ? (initial?.recurrenceRule ?? '') : '',
  );
  const [location, setLocation] = useState(initial?.location ?? '');
  const [uri, setUri] = useState(initial?.uri ?? '');
  const [categoriesText, setCategoriesText] = useState(initial?.categories.join(', ') ?? '');
  const [description, setDescription] = useState(initial?.description ?? '');
  const [requestId] = useState(() => generateUuidV4());
  const [expanded, setExpanded] = useState(
    Boolean(uri || categoriesText || priority || confirmation === 'CANCELLED'),
  );

  const zones = [...new Set([localTz, timeZone, ...COMMON_TIME_ZONES])];
  const priorities = [
    { id: 0, label: t('calendar.priority.none') },
    { id: 1, label: t('calendar.priority.high') },
    { id: 5, label: t('calendar.priority.medium') },
    { id: 9, label: t('calendar.priority.low') },
  ];
  if (priority && !priorities.some((p) => p.id === priority)) {
    priorities.push({ id: priority, label: t('calendar.priority.custom', { priority }) });
  }

  const firstDay = toCalendarDate(start);
  const lastDay = toCalendarDate(end);
  const daySpan = lastDay.compare(firstDay);
  const durationMinutes =
    (end.toDate(timeZone).getTime() - start.toDate(timeZone).getTime()) / 60000;
  const invalid = allDay ? daySpan < 0 : durationMinutes < 0;
  const isApproximateTimed = !allDay && approximate;

  const dateLabel = new Intl.DateTimeFormat(locale, { month: 'short', timeZone: 'UTC' }).format(
    firstDay.toDate('UTC'),
  );
  const durationText = allDay
    ? t('calendar.dialog.event.days', { count: Math.max(1, daySpan + 1) })
    : formatCompoundDuration(durationMinutes, t, false);

  function moveStart(next: CalendarDateTime) {
    const days = toCalendarDate(next).compare(firstDay);
    const minutes = allDay ? 0 : (next.hour - start.hour) * 60 + next.minute - start.minute;
    setRange({ start: next, end: end.add({ days, minutes }) });
  }

  const saveMutation = useMutation({
    mutationFn: async (payload: CalendarEventWriteInput) => {
      if (mode === 'edit' && eventName) {
        return api.updateEvent(eventName, payload);
      }
      let targetCal = calendarName;
      if (!targetCal) {
        const createdCal = await api.createCalendar({
          displayName: t('calendar.common.defaultPersonalName'),
          color: CALENDAR_COLORS[0],
          timeZone: localTz,
          requestId: generateUuidV4(),
        });
        targetCal = createdCal.name;
        setCalendarName(targetCal);
      }
      return api.createEvent(targetCal, payload, requestId);
    },
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['calendar-calendars'] }),
        queryClient.invalidateQueries({ queryKey: ['calendar-occurrences'] }),
        ...(eventName
          ? [queryClient.invalidateQueries({ queryKey: ['calendar-event', eventName] })]
          : []),
      ]);
      context.notify({
        tone: 'positive',
        title:
          mode === 'edit' ? t('calendar.toast.eventUpdated') : t('calendar.toast.eventCreated'),
      });
      if (mode === 'create' || !initial?.recurrenceRule) {
        selectDate(allDay ? firstDay.toString() : dateToKey(start.toDate(timeZone)));
      }
      onClose();
    },
  });

  const pending = saveMutation.isPending;
  const disabled =
    pending || !summary.trim() || invalid || (recurrencePreset === 'custom' && !customRrule.trim());

  function submit() {
    if (disabled) {
      return;
    }
    saveMutation.mutate({
      summary: summary.trim(),
      description: description.trim(),
      location: location.trim(),
      uri: uri.trim(),
      allDay,
      approximate: isApproximateTimed,
      timeZone,
      confirmation,
      priority,
      categories: categoriesText
        .split(',')
        .map((c) => c.trim())
        .filter(Boolean),
      recurrenceRule: rruleForPreset(recurrencePreset, customRrule),
      ...(allDay
        ? {
            startDate: keyToCivil(firstDay.toString()),
            endDate: keyToCivil(lastDay.add({ days: 1 }).toString()),
          }
        : {
            startTime: start.toDate(timeZone).toISOString(),
            endTime: end.toDate(timeZone).toISOString(),
          }),
    });
  }

  return (
    <Dialog size="M" isKeyboardDismissDisabled={pending}>
      <Heading slot="title">
        {mode === 'edit'
          ? t('calendar.dialog.event.editTitle')
          : t('calendar.dialog.event.createTitle')}
      </Heading>
      <Content>
        <form
          id={formId}
          className="lth-cal-editor"
          style={{ '--event-color': calendar?.color || CALENDAR_COLORS[0] } as React.CSSProperties}
          onSubmit={(e) => {
            e.preventDefault();
            submit();
          }}
        >
          <div className="lth-cal-editor-identity">
            <div
              className={`lth-cal-date-tile${isApproximateTimed ? ' is-approximate' : ''}`}
              aria-hidden="true"
            >
              <span>{dateLabel}</span>
              <strong>{start.day}</strong>
            </div>
            <div className="lth-cal-editor-title">
              <TextField
                aria-label={t('calendar.dialog.event.summaryLabel')}
                size="XL"
                placeholder={t('calendar.dialog.event.summaryPlaceholder')}
                autoFocus
                isRequired
                isDisabled={pending}
                styles={fullWidthStyle}
                value={summary}
                onChange={setSummary}
              />
              <div className="lth-cal-editor-calendar">
                <span className="lth-cal-editor-dot" aria-hidden="true" />
                {mode === 'create' && writableCalendars.length > 0 ? (
                  <Picker
                    size="S"
                    isQuiet
                    aria-label={t('calendar.dialog.event.calendarLabel')}
                    selectedKey={calendarName}
                    isDisabled={pending}
                    onSelectionChange={(key) => {
                      if (key) {
                        setCalendarName(String(key));
                      }
                    }}
                  >
                    {writableCalendars.map((cal) => (
                      <PickerItem key={cal.name} id={cal.name}>
                        {resolveCalendarDisplayName(cal, locale)}
                      </PickerItem>
                    ))}
                  </Picker>
                ) : (
                  <span>
                    {calendar
                      ? resolveCalendarDisplayName(calendar, locale)
                      : t('calendar.dialog.event.calendarAutoHint', {
                          name: t('calendar.common.defaultPersonalName'),
                        })}
                  </span>
                )}
                {confirmation === 'TENTATIVE' ? (
                  <span className="lth-cal-editor-tentative-bar">
                    <span className="lth-cal-tentative-chip">
                      {t('calendar.confirmation.TENTATIVE')}
                    </span>
                    <button
                      type="button"
                      className="lth-cal-confirm-inline-btn"
                      disabled={pending}
                      onClick={() => setConfirmation('CONFIRMED')}
                    >
                      <CheckmarkIcon />
                      <span>{t('calendar.dialog.event.markConfirmed')}</span>
                    </button>
                  </span>
                ) : null}
              </div>
            </div>
          </div>

          <section
            className={`lth-cal-editor-schedule${isApproximateTimed ? ' is-approximate' : ''}`}
            aria-label={t('calendar.dialog.event.schedule')}
          >
            <div className="lth-cal-schedule-head">
              <span className="lth-cal-schedule-lead">
                <ClockIcon />
                <strong>{t('calendar.dialog.event.schedule')}</strong>
                {!invalid ? (
                  <span className="lth-cal-duration-pill lth-cal-tabular">
                    {isApproximateTimed ? `~${durationText}` : durationText}
                  </span>
                ) : null}
              </span>
              <div className="lth-cal-schedule-switches">
                <Switch
                  size="S"
                  isSelected={isApproximateTimed}
                  isDisabled={pending || allDay}
                  onChange={setApproximate}
                >
                  {t('calendar.common.approximate')}
                </Switch>
                <Switch
                  size="S"
                  isSelected={allDay}
                  isDisabled={pending}
                  onChange={(value) => {
                    if (!end.hour && !end.minute && (value ? daySpan > 0 : daySpan >= 0)) {
                      setRange({ start, end: end.add({ days: value ? -1 : 1 }) });
                    }
                    setAllDay(value);
                  }}
                >
                  {t('calendar.common.allDay')}
                </Switch>
              </div>
            </div>

            <div className="lth-cal-schedule-body">
              <div
                className={`lth-cal-schedule-rail${isApproximateTimed ? ' is-approximate' : ''}`}
                aria-hidden="true"
              >
                <span className="lth-cal-rail-dot is-start" />
                <span className="lth-cal-rail-stem" />
                <span className="lth-cal-rail-dot is-end" />
              </div>
              <div className="lth-cal-schedule-rows">
                <ScheduleRow
                  start
                  value={start}
                  onChange={moveStart}
                  allDay={allDay}
                  disabled={pending}
                />
                <ScheduleRow
                  start={false}
                  value={end}
                  onChange={(value) => setRange({ start, end: value })}
                  allDay={allDay}
                  disabled={pending}
                  isInvalid={invalid}
                  referenceStart={start}
                  onSelectDurationMinutes={(minutes) =>
                    setRange({ start, end: start.add({ minutes }) })
                  }
                />
              </div>
            </div>

            {invalid ? (
              <p className="lth-cal-schedule-error" role="alert">
                {t('calendar.dialog.event.invalidRange')}
              </p>
            ) : null}

            <div className="lth-cal-editor-options">
              <Picker
                isQuiet
                size="S"
                aria-label={t('calendar.dialog.event.recurrenceLabel')}
                selectedKey={recurrencePreset}
                isDisabled={pending}
                onSelectionChange={(key) => {
                  if (key) {
                    setRecurrencePreset(String(key) as RecurrencePreset);
                  }
                }}
              >
                <PickerItem id="none">{t('calendar.dialog.event.recurrenceNone')}</PickerItem>
                <PickerItem id="daily">{t('calendar.dialog.event.recurrenceDaily')}</PickerItem>
                <PickerItem id="weekly">{t('calendar.dialog.event.recurrenceWeekly')}</PickerItem>
                <PickerItem id="monthly">{t('calendar.dialog.event.recurrenceMonthly')}</PickerItem>
                <PickerItem id="yearly">{t('calendar.dialog.event.recurrenceYearly')}</PickerItem>
                <PickerItem id="custom">{t('calendar.dialog.event.recurrenceCustom')}</PickerItem>
              </Picker>
              {!allDay ? (
                <Picker
                  isQuiet
                  size="S"
                  aria-label={t('calendar.dialog.event.timeZoneLabel')}
                  selectedKey={timeZone}
                  isDisabled={pending}
                  onSelectionChange={(key) => {
                    if (key) {
                      setTimeZone(String(key));
                    }
                  }}
                >
                  {zones.map((tz) => (
                    <PickerItem key={tz} id={tz}>
                      {tz}
                    </PickerItem>
                  ))}
                </Picker>
              ) : null}
            </div>

            {recurrencePreset === 'custom' ? (
              <TextField
                label={t('calendar.dialog.event.customRruleLabel')}
                placeholder={t('calendar.dialog.event.customRrulePlaceholder')}
                styles={fullWidthStyle}
                isRequired
                value={customRrule}
                isDisabled={pending}
                onChange={setCustomRrule}
              />
            ) : null}
          </section>

          <div className="lth-cal-editor-field">
            <LocationIcon />
            <TextField
              aria-label={t('calendar.dialog.event.locationLabel')}
              placeholder={t('calendar.dialog.event.locationPlaceholder')}
              styles={fullWidthStyle}
              value={location}
              onChange={setLocation}
              isDisabled={pending}
            />
          </div>

          <div className="lth-cal-editor-field">
            <NoteIcon />
            <TextArea
              aria-label={t('calendar.dialog.event.descriptionLabel')}
              placeholder={t('calendar.dialog.event.descriptionPlaceholder')}
              styles={fullWidthStyle}
              value={description}
              onChange={setDescription}
              isDisabled={pending}
            />
          </div>

          <details
            className="lth-cal-editor-details"
            open={expanded}
            onToggle={(e) => {
              const details = e.currentTarget;
              if (details.open && !expanded) {
                details.scrollIntoView({ block: 'nearest' });
              }
              setExpanded(details.open);
            }}
          >
            <summary>{t('calendar.dialog.event.options')}</summary>
            <div className="lth-cal-extra-fields">
              <TextField
                label={t('calendar.dialog.event.uriLabel')}
                type="url"
                placeholder={t('calendar.dialog.event.uriPlaceholder')}
                isDisabled={pending}
                styles={fullWidthStyle}
                value={uri}
                onChange={setUri}
              />
              <TextField
                label={t('calendar.dialog.event.categoriesLabel')}
                placeholder={t('calendar.dialog.event.categoriesPlaceholder')}
                isDisabled={pending}
                styles={fullWidthStyle}
                value={categoriesText}
                onChange={setCategoriesText}
              />
              <div className="lth-cal-form-grid-2">
                <Picker
                  label={t('calendar.dialog.event.confirmationLabel')}
                  selectedKey={confirmation}
                  isDisabled={pending}
                  styles={fullWidthStyle}
                  onSelectionChange={(key) => {
                    if (key) {
                      setConfirmation(String(key) as EventConfirmation);
                    }
                  }}
                >
                  <PickerItem id="CONFIRMED">{t('calendar.confirmation.CONFIRMED')}</PickerItem>
                  <PickerItem id="TENTATIVE">{t('calendar.confirmation.TENTATIVE')}</PickerItem>
                  <PickerItem id="CANCELLED">{t('calendar.confirmation.CANCELLED')}</PickerItem>
                </Picker>
                <Picker
                  label={t('calendar.dialog.event.priorityLabel')}
                  selectedKey={priority}
                  isDisabled={pending}
                  styles={fullWidthStyle}
                  onSelectionChange={(key) => {
                    if (key !== null) {
                      setPriority(Number(key));
                    }
                  }}
                >
                  {priorities.map((item) => (
                    <PickerItem key={item.id} id={item.id}>
                      {item.label}
                    </PickerItem>
                  ))}
                </Picker>
              </div>
            </div>
          </details>

          {saveMutation.error ? (
            <InlineAlert variant="negative" fillStyle="subtleFill">
              <Content>{formatCalendarError(saveMutation.error, t)}</Content>
            </InlineAlert>
          ) : null}
        </form>
      </Content>
      <ButtonGroup>
        <Button variant="secondary" isDisabled={pending} onPress={onClose}>
          {t('calendar.common.cancel')}
        </Button>
        <Button
          variant="accent"
          type="submit"
          form={formId}
          isPending={pending}
          isDisabled={disabled}
        >
          <Text>{mode === 'edit' ? t('calendar.common.save') : t('calendar.common.create')}</Text>
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}
