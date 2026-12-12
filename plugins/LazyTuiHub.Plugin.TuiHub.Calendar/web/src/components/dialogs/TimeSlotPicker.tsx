import {
  type CalendarDate,
  type CalendarDateTime,
  Time,
  toCalendarDate,
} from '@internationalized/date';
import { Calendar, DateField, Popover, TimeField } from '@react-spectrum/s2';
import CheckmarkIcon from '@react-spectrum/s2/icons/Checkmark';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import {
  type KeyboardEvent,
  useCallback,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
} from 'react';
import { useCalendarI18n } from '../../i18n';

interface TimeSlotOption {
  readonly id: string;
  readonly totalMinutes: number;
  readonly time: Time;
  readonly isMajor: boolean;
}

const QUARTER_HOUR_SLOTS: readonly TimeSlotOption[] = Array.from({ length: 96 }, (_, index) => {
  const totalMinutes = index * 15;
  const hour = Math.floor(totalMinutes / 60);
  const minute = totalMinutes % 60;
  const time = new Time(hour, minute);
  return {
    id: `${String(hour).padStart(2, '0')}:${String(minute).padStart(2, '0')}`,
    totalMinutes,
    time,
    isMajor: minute === 0 || minute === 30,
  };
});

const QUICK_DURATION_PRESETS = [30, 45, 60, 90, 120, 180] as const;

const fullWidthStyle = style({ width: 'full' });

export function formatCompoundDuration(
  totalMinutes: number,
  t: ReturnType<typeof useCalendarI18n>['t'],
  compact = false,
): string {
  const rounded = Math.max(0, Math.round(totalMinutes));
  if (rounded === 0) {
    return compact
      ? t('calendar.dialog.event.durationMinuteShort', { count: 0 })
      : t('calendar.dialog.event.minutes', { count: 0 });
  }
  const days = Math.floor(rounded / 1440);
  const hours = Math.floor((rounded % 1440) / 60);
  const minutes = rounded % 60;
  const parts: string[] = [];
  if (days > 0) {
    parts.push(
      compact
        ? t('calendar.dialog.event.durationDayShort', { count: days })
        : t('calendar.dialog.event.days', { count: days }),
    );
  }
  if (hours > 0) {
    parts.push(
      compact
        ? t('calendar.dialog.event.durationHourShort', { count: hours })
        : t('calendar.dialog.event.hours', { count: hours }),
    );
  }
  if (minutes > 0) {
    parts.push(
      compact
        ? t('calendar.dialog.event.durationMinuteShort', { count: minutes })
        : t('calendar.dialog.event.minutes', { count: minutes }),
    );
  }
  return parts.join(' ');
}

function useFieldPopover(disabled: boolean) {
  const wrapperRef = useRef<HTMLDivElement | null>(null);
  const popoverRef = useRef<HTMLDivElement | null>(null);
  const pointerOnTriggerRef = useRef(false);
  const [open, setOpen] = useState(false);
  const [focusPopoverOnOpen, setFocusPopoverOnOpen] = useState(false);

  const restoreFocusToField = useCallback(() => {
    wrapperRef.current?.querySelector<HTMLElement>('[role="spinbutton"], [tabindex="0"]')?.focus();
  }, []);

  useEffect(() => {
    if (disabled) {
      setOpen(false);
      setFocusPopoverOnOpen(false);
    }
  }, [disabled]);

  useEffect(() => {
    const wrapper = wrapperRef.current;
    if (!wrapper) {
      return;
    }

    const handlePointerDown = (event: PointerEvent) => {
      if (disabled || event.button !== 0) {
        return;
      }
      pointerOnTriggerRef.current = true;
      window.setTimeout(() => {
        pointerOnTriggerRef.current = false;
      }, 0);
      if (event.pointerType !== 'touch') {
        setFocusPopoverOnOpen(false);
        setOpen(true);
      }
    };

    const handleClick = (event: MouseEvent) => {
      if (disabled || event.button !== 0) {
        return;
      }
      setFocusPopoverOnOpen(false);
      setOpen(true);
    };

    const handleKeyDown = (event: globalThis.KeyboardEvent) => {
      if (disabled) {
        return;
      }
      if ((event.altKey && event.key === 'ArrowDown') || event.key === 'F4') {
        event.preventDefault();
        setFocusPopoverOnOpen(true);
        setOpen(true);
      }
    };

    const handleFocusOut = (event: FocusEvent) => {
      const next = event.relatedTarget as Node | null;
      if (next && !wrapper.contains(next) && !popoverRef.current?.contains(next)) {
        setOpen(false);
        setFocusPopoverOnOpen(false);
      }
    };

    wrapper.addEventListener('pointerdown', handlePointerDown, true);
    wrapper.addEventListener('click', handleClick);
    wrapper.addEventListener('keydown', handleKeyDown);
    wrapper.addEventListener('focusout', handleFocusOut);
    return () => {
      wrapper.removeEventListener('pointerdown', handlePointerDown, true);
      wrapper.removeEventListener('click', handleClick);
      wrapper.removeEventListener('keydown', handleKeyDown);
      wrapper.removeEventListener('focusout', handleFocusOut);
    };
  }, [disabled]);

  useEffect(() => {
    if (!open) {
      return;
    }

    const handleDocumentPointerDown = (event: PointerEvent) => {
      const target = event.target as Node | null;
      if (!target) {
        return;
      }
      if (wrapperRef.current?.contains(target) || popoverRef.current?.contains(target)) {
        return;
      }
      setOpen(false);
      setFocusPopoverOnOpen(false);
    };

    const handleDocumentKeyDown = (event: globalThis.KeyboardEvent) => {
      if (event.key !== 'Escape') {
        return;
      }
      event.preventDefault();
      event.stopPropagation();
      const wasInPopover =
        document.activeElement !== null &&
        (popoverRef.current?.contains(document.activeElement) ?? false);
      setOpen(false);
      setFocusPopoverOnOpen(false);
      if (wasInPopover) {
        restoreFocusToField();
      }
    };

    document.addEventListener('pointerdown', handleDocumentPointerDown, true);
    document.addEventListener('keydown', handleDocumentKeyDown, true);
    return () => {
      document.removeEventListener('pointerdown', handleDocumentPointerDown, true);
      document.removeEventListener('keydown', handleDocumentKeyDown, true);
    };
  }, [open, restoreFocusToField]);

  const handleOpenChange = (nextOpen: boolean) => {
    if (!nextOpen && pointerOnTriggerRef.current) {
      return;
    }
    setOpen(nextOpen);
    if (!nextOpen) {
      setFocusPopoverOnOpen(false);
    }
  };

  const closeAfterSelect = () => {
    const wasInPopover =
      document.activeElement !== null &&
      (popoverRef.current?.contains(document.activeElement) ?? false);
    setOpen(false);
    setFocusPopoverOnOpen(false);
    if (wasInPopover) {
      restoreFocusToField();
    }
  };

  return {
    wrapperRef,
    popoverRef,
    open,
    focusPopoverOnOpen,
    handleOpenChange,
    closeAfterSelect,
  };
}

interface DatePopoverContentProps {
  readonly value: CalendarDate;
  readonly label: string;
  readonly autoFocus: boolean;
  readonly onSelectDate: (date: CalendarDate) => void;
}

function DatePopoverContent({ value, label, autoFocus, onSelectDate }: DatePopoverContentProps) {
  const [focusedDate, setFocusedDate] = useState<CalendarDate>(value);

  useEffect(() => {
    setFocusedDate(value);
  }, [value]);

  return (
    <Calendar
      aria-label={label}
      firstDayOfWeek="mon"
      visibleMonths={1}
      autoFocus={autoFocus}
      value={value}
      focusedValue={focusedDate}
      onFocusChange={setFocusedDate}
      onChange={onSelectDate}
    />
  );
}

export interface DateFieldPickerProps {
  readonly value: CalendarDate;
  readonly onChange: (next: CalendarDate) => void;
  readonly size: 'S' | 'M';
  readonly label: string;
  readonly disabled: boolean;
  readonly isInvalid?: boolean;
}

export function DateFieldPicker({
  value,
  onChange,
  size,
  label,
  disabled,
  isInvalid = false,
}: DateFieldPickerProps) {
  const { wrapperRef, popoverRef, open, focusPopoverOnOpen, handleOpenChange, closeAfterSelect } =
    useFieldPopover(disabled);

  return (
    <div
      ref={wrapperRef}
      className="lth-cal-field-picker lth-cal-date-picker"
      data-size={size}
      data-open={open ? 'true' : undefined}
    >
      <DateField
        size={size}
        aria-label={label}
        styles={fullWidthStyle}
        isRequired
        isDisabled={disabled}
        isInvalid={isInvalid}
        value={value}
        onChange={(next) => {
          if (next) {
            onChange(next);
          }
        }}
      />
      <Popover
        triggerRef={wrapperRef}
        isNonModal
        isOpen={open}
        onOpenChange={handleOpenChange}
        hideArrow
        padding="none"
        placement="bottom start"
        offset={6}
      >
        {open ? (
          <div ref={popoverRef} className="lth-cal-date-popover">
            <DatePopoverContent
              value={value}
              label={label}
              autoFocus={focusPopoverOnOpen}
              onSelectDate={(next) => {
                onChange(next);
                closeAfterSelect();
              }}
            />
          </div>
        ) : null}
      </Popover>
    </div>
  );
}

interface TimeSlotPopoverContentProps {
  readonly value: Time;
  readonly label: string;
  readonly autoFocus: boolean;
  readonly referenceStart?: CalendarDateTime;
  readonly currentDate?: CalendarDate;
  readonly onSelectSlot: (time: Time) => void;
  readonly onSelectDuration?: (minutes: number) => void;
}

function TimeSlotPopoverContent({
  value,
  label,
  autoFocus,
  referenceStart,
  currentDate,
  onSelectSlot,
  onSelectDuration,
}: TimeSlotPopoverContentProps) {
  const { t } = useCalendarI18n();
  const listRef = useRef<HTMLDivElement | null>(null);
  const currentTotalMinutes = value.hour * 60 + value.minute;
  const nearestSlotMinutes = Math.min(23 * 60 + 45, Math.round(currentTotalMinutes / 15) * 15);
  const activeId = `${String(value.hour).padStart(2, '0')}:${String(value.minute).padStart(2, '0')}`;

  const dayDiff =
    referenceStart && currentDate ? currentDate.compare(toCalendarDate(referenceStart)) : null;
  const referenceStartMinutes = referenceStart
    ? referenceStart.hour * 60 + referenceStart.minute
    : null;
  const currentDurationMinutes =
    dayDiff !== null && referenceStartMinutes !== null
      ? dayDiff * 1440 + currentTotalMinutes - referenceStartMinutes
      : null;

  useLayoutEffect(() => {
    const list = listRef.current;
    if (!list) {
      return;
    }
    const target =
      list.querySelector<HTMLButtonElement>('[data-slot-active="true"]') ??
      list.querySelector<HTMLButtonElement>(`[data-slot-minutes="${nearestSlotMinutes}"]`);
    if (target) {
      list.scrollTop = Math.max(
        0,
        target.offsetTop - (list.clientHeight - target.clientHeight) / 2,
      );
      if (autoFocus) {
        target.focus({ preventScroll: true });
      }
    }
  }, [nearestSlotMinutes, autoFocus]);

  const handleListKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    const list = listRef.current;
    if (!list) {
      return;
    }
    const options = Array.from(list.querySelectorAll<HTMLButtonElement>('[role="option"]'));
    if (options.length === 0) {
      return;
    }
    const activeIndex = options.indexOf(document.activeElement as HTMLButtonElement);
    let nextIndex = -1;
    if (event.key === 'ArrowDown') {
      nextIndex = activeIndex >= 0 ? Math.min(options.length - 1, activeIndex + 1) : 0;
    } else if (event.key === 'ArrowUp') {
      nextIndex = activeIndex >= 0 ? Math.max(0, activeIndex - 1) : options.length - 1;
    } else if (event.key === 'Home') {
      nextIndex = 0;
    } else if (event.key === 'End') {
      nextIndex = options.length - 1;
    }
    if (nextIndex >= 0) {
      event.preventDefault();
      options[nextIndex].focus();
      options[nextIndex].scrollIntoView({ block: 'nearest' });
    }
  };

  const showDurationPresets = Boolean(referenceStart && onSelectDuration);

  return (
    <>
      {showDurationPresets && onSelectDuration ? (
        <fieldset
          className="lth-cal-duration-presets"
          aria-label={t('calendar.dialog.event.quickDurationAria')}
        >
          {QUICK_DURATION_PRESETS.map((minutes) => {
            const isCurrentPreset = currentDurationMinutes === minutes;
            const presetLabel =
              minutes > 60 && minutes % 60 === 30
                ? t('calendar.dialog.event.durationHourShort', { count: minutes / 60 })
                : formatCompoundDuration(minutes, t, true);
            return (
              <button
                key={minutes}
                type="button"
                className={`lth-cal-duration-chip lth-cal-tabular${isCurrentPreset ? ' is-selected' : ''}`}
                onClick={() => onSelectDuration(minutes)}
              >
                {presetLabel}
              </button>
            );
          })}
        </fieldset>
      ) : null}

      <div
        ref={listRef}
        className="lth-cal-time-slot-list"
        role="listbox"
        aria-label={label}
        onKeyDown={handleListKeyDown}
      >
        {QUARTER_HOUR_SLOTS.map((slot) => {
          const isExact = slot.id === activeId;
          const deltaMinutes =
            dayDiff !== null && referenceStartMinutes !== null
              ? dayDiff * 1440 + slot.totalMinutes - referenceStartMinutes
              : null;
          const isBeforeStart = deltaMinutes !== null && deltaMinutes < 0;
          const durationHint =
            deltaMinutes !== null && deltaMinutes > 0 && deltaMinutes <= 1440
              ? formatCompoundDuration(deltaMinutes, t, true)
              : null;

          return (
            <button
              key={slot.id}
              type="button"
              role="option"
              aria-selected={isExact}
              data-slot-active={isExact ? 'true' : undefined}
              data-slot-minutes={slot.totalMinutes}
              className={`lth-cal-time-slot lth-cal-tabular${slot.isMajor ? ' is-major' : ''}${isExact ? ' is-selected' : ''}${isBeforeStart ? ' is-before-start' : ''}`}
              onClick={() => onSelectSlot(slot.time)}
            >
              <span className="lth-cal-time-slot-lead">
                <span className="lth-cal-time-slot-check" aria-hidden="true">
                  {isExact ? <CheckmarkIcon /> : null}
                </span>
                <span>{slot.id}</span>
              </span>
              {durationHint ? <span className="lth-cal-time-slot-hint">{durationHint}</span> : null}
            </button>
          );
        })}
      </div>
    </>
  );
}

export interface TimeSlotPickerProps {
  readonly value: Time;
  readonly onChange: (next: Time) => void;
  readonly size: 'S' | 'M';
  readonly label: string;
  readonly disabled: boolean;
  readonly isInvalid?: boolean;
  readonly referenceStart?: CalendarDateTime;
  readonly currentDate?: CalendarDate;
  readonly onSelectDurationMinutes?: (minutes: number) => void;
}

export function TimeSlotPicker({
  value,
  onChange,
  size,
  label,
  disabled,
  isInvalid = false,
  referenceStart,
  currentDate,
  onSelectDurationMinutes,
}: TimeSlotPickerProps) {
  const { wrapperRef, popoverRef, open, focusPopoverOnOpen, handleOpenChange, closeAfterSelect } =
    useFieldPopover(disabled);
  const showDurationPresets = Boolean(referenceStart && onSelectDurationMinutes);

  return (
    <div
      ref={wrapperRef}
      className="lth-cal-field-picker lth-cal-time-picker"
      data-size={size}
      data-open={open ? 'true' : undefined}
    >
      <TimeField
        size={size}
        hourCycle={24}
        aria-label={label}
        styles={fullWidthStyle}
        isRequired
        isDisabled={disabled}
        isInvalid={isInvalid}
        value={value}
        onChange={(next) => {
          if (next) {
            onChange(next);
          }
        }}
      />
      <Popover
        triggerRef={wrapperRef}
        isNonModal
        isOpen={open}
        onOpenChange={handleOpenChange}
        hideArrow
        padding="none"
        placement="bottom end"
        shouldFlip
        offset={6}
      >
        {open ? (
          <div
            ref={popoverRef}
            className={`lth-cal-time-popover${showDurationPresets ? ' has-durations' : ''}`}
          >
            <TimeSlotPopoverContent
              value={value}
              label={label}
              autoFocus={focusPopoverOnOpen}
              referenceStart={referenceStart}
              currentDate={currentDate}
              onSelectSlot={(next) => {
                onChange(next);
                closeAfterSelect();
              }}
              onSelectDuration={
                onSelectDurationMinutes
                  ? (minutes) => {
                      onSelectDurationMinutes(minutes);
                      closeAfterSelect();
                    }
                  : undefined
              }
            />
          </div>
        ) : null}
      </Popover>
    </div>
  );
}
