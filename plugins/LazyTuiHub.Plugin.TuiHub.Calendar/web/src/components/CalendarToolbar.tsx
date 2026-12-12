import { ActionButton, Button, SearchField, Text, ToggleButton } from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import ChevronLeftIcon from '@react-spectrum/s2/icons/ChevronLeft';
import ChevronRightIcon from '@react-spectrum/s2/icons/ChevronRight';
import LayoutIcon from '@react-spectrum/s2/icons/Layout';
import ListBulletedIcon from '@react-spectrum/s2/icons/ListBulleted';
import SearchIcon from '@react-spectrum/s2/icons/Search';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { type KeyboardEvent, useState } from 'react';
import { formatRangeHeading } from '../dateUtils';
import { useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarViewMode } from '../types';

interface CalendarToolbarProps {
  readonly canWrite: boolean;
  readonly onNewEvent: () => void;
}

const VIEW_MODES: readonly CalendarViewMode[] = ['day', 'week', 'month', 'year'];

const desktopSearchStyle = style({
  width: 200,
  minWidth: 140,
  flexShrink: 1,
});

const mobileSearchStyle = style({
  width: 'full',
});

export function CalendarToolbar({ canWrite, onNewEvent }: CalendarToolbarProps) {
  const { locale, t } = useCalendarI18n();
  const layoutMode = useCalendarStore((s) => s.layoutMode);
  const viewMode = useCalendarStore((s) => s.viewMode);
  const anchorDateKey = useCalendarStore((s) => s.anchorDateKey);
  const searchQuery = useCalendarStore((s) => s.searchQuery);
  const sidebarOpen = useCalendarStore((s) => s.sidebarOpen);
  const inspectorOpen = useCalendarStore((s) => s.inspectorOpen);
  const overlaySidebarOpen = useCalendarStore((s) => s.overlaySidebarOpen);
  const overlayInspectorOpen = useCalendarStore((s) => s.overlayInspectorOpen);

  const setViewMode = useCalendarStore((s) => s.setViewMode);
  const goToToday = useCalendarStore((s) => s.goToToday);
  const stepPeriod = useCalendarStore((s) => s.stepPeriod);
  const setSearchQuery = useCalendarStore((s) => s.setSearchQuery);
  const toggleSidebar = useCalendarStore((s) => s.toggleSidebar);
  const setInspectorOpen = useCalendarStore((s) => s.setInspectorOpen);

  const [mobileSearchOpen, setMobileSearchOpen] = useState(false);

  const isMobile = layoutMode === 'mobile';
  const isSidebarActive = layoutMode === 'wide' ? sidebarOpen : overlaySidebarOpen;
  const isInspectorActive = layoutMode === 'wide' ? inspectorOpen : overlayInspectorOpen;
  const rangeHeading = formatRangeHeading(anchorDateKey, viewMode, locale, isMobile);
  const activeViewIndex = Math.max(0, VIEW_MODES.indexOf(viewMode));
  const showMobileSearch = mobileSearchOpen || searchQuery.trim().length > 0;

  const viewLabel = (mode: CalendarViewMode): string => {
    switch (mode) {
      case 'day':
        return t('calendar.toolbar.viewDay');
      case 'week':
        return t('calendar.toolbar.viewWeek');
      case 'month':
        return t('calendar.toolbar.viewMonth');
      case 'year':
        return t('calendar.toolbar.viewYear');
    }
  };

  const handleSwitcherKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') {
      return;
    }
    event.preventDefault();
    event.stopPropagation();
    const delta = event.key === 'ArrowRight' ? 1 : -1;
    const nextIdx = (activeViewIndex + delta + VIEW_MODES.length) % VIEW_MODES.length;
    setViewMode(VIEW_MODES[nextIdx]);
    event.currentTarget
      .querySelector<HTMLButtonElement>(`[data-cal-view-tab="${VIEW_MODES[nextIdx]}"]`)
      ?.focus();
  };

  const renderViewSwitcher = (fullWidth: boolean) => (
    <div
      role="tablist"
      aria-label={t('calendar.toolbar.viewSwitcherAria')}
      className={`lth-cal-view-switcher${fullWidth ? ' is-full-width' : ''}`}
      style={{ '--active-view-index': activeViewIndex } as React.CSSProperties}
      onKeyDown={handleSwitcherKeyDown}
    >
      <span className="lth-cal-view-thumb" aria-hidden="true" />
      {VIEW_MODES.map((mode) => {
        const selected = viewMode === mode;
        return (
          <button
            key={mode}
            type="button"
            role="tab"
            aria-selected={selected}
            tabIndex={selected ? 0 : -1}
            data-cal-view-tab={mode}
            className={`lth-cal-view-tab${selected ? ' is-selected' : ''}`}
            onClick={() => setViewMode(mode)}
          >
            {viewLabel(mode)}
          </button>
        );
      })}
    </div>
  );

  if (isMobile) {
    return (
      <section className="lth-cal-toolbar is-mobile" aria-label={t('calendar.toolbar.ariaLabel')}>
        <div className="lth-cal-toolbar-mobile-top">
          <ActionButton
            isQuiet
            size="S"
            aria-label={t('calendar.toolbar.toggleSidebar')}
            aria-pressed={isSidebarActive}
            onPress={toggleSidebar}
          >
            <ListBulletedIcon />
          </ActionButton>

          <h1 className="lth-cal-range-heading lth-cal-tabular">{rangeHeading}</h1>

          <div className="lth-cal-mobile-quick-nav">
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('calendar.toolbar.prevPeriod')}
              onPress={() => stepPeriod(-1)}
            >
              <ChevronLeftIcon />
            </ActionButton>
            <button type="button" className="lth-cal-today-pill" onClick={goToToday}>
              {t('calendar.toolbar.today')}
            </button>
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('calendar.toolbar.nextPeriod')}
              onPress={() => stepPeriod(1)}
            >
              <ChevronRightIcon />
            </ActionButton>
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('calendar.toolbar.toggleSearch')}
              aria-pressed={showMobileSearch}
              onPress={() => {
                if (showMobileSearch && searchQuery.trim().length > 0) {
                  setSearchQuery('');
                  setMobileSearchOpen(false);
                } else {
                  setMobileSearchOpen((prev) => !prev);
                }
              }}
            >
              <SearchIcon />
            </ActionButton>
            {canWrite ? (
              <ActionButton
                size="S"
                aria-label={t('calendar.toolbar.newEvent')}
                onPress={onNewEvent}
              >
                <AddIcon />
              </ActionButton>
            ) : null}
          </div>
        </div>

        <div className="lth-cal-toolbar-mobile-switcher">{renderViewSwitcher(true)}</div>

        {showMobileSearch ? (
          <div className="lth-cal-toolbar-mobile-search">
            <SearchField
              aria-label={t('calendar.toolbar.searchAria')}
              placeholder={t('calendar.toolbar.searchPlaceholder')}
              size="S"
              value={searchQuery}
              onChange={setSearchQuery}
              styles={mobileSearchStyle}
            />
          </div>
        ) : null}
      </section>
    );
  }

  return (
    <section className="lth-cal-toolbar" aria-label={t('calendar.toolbar.ariaLabel')}>
      <div className="lth-cal-toolbar-row">
        <div className="lth-cal-toolbar-nav">
          <ActionButton
            isQuiet
            size="S"
            aria-label={t('calendar.toolbar.toggleSidebar')}
            aria-pressed={isSidebarActive}
            onPress={toggleSidebar}
          >
            <ListBulletedIcon />
          </ActionButton>

          <ActionButton size="S" onPress={goToToday}>
            <Text>{t('calendar.toolbar.today')}</Text>
          </ActionButton>

          <div className="lth-cal-steppers">
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('calendar.toolbar.prevPeriod')}
              onPress={() => stepPeriod(-1)}
            >
              <ChevronLeftIcon />
            </ActionButton>
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('calendar.toolbar.nextPeriod')}
              onPress={() => stepPeriod(1)}
            >
              <ChevronRightIcon />
            </ActionButton>
          </div>

          <h1 className="lth-cal-range-heading lth-cal-tabular">{rangeHeading}</h1>
        </div>

        <div className="lth-cal-toolbar-actions">
          <SearchField
            aria-label={t('calendar.toolbar.searchAria')}
            placeholder={t('calendar.toolbar.searchPlaceholder')}
            size="S"
            value={searchQuery}
            onChange={setSearchQuery}
            styles={desktopSearchStyle}
          />

          {renderViewSwitcher(false)}

          {canWrite ? (
            <Button variant="accent" size="S" onPress={onNewEvent}>
              <AddIcon />
              <Text>{t('calendar.toolbar.newEvent')}</Text>
            </Button>
          ) : null}

          <ToggleButton
            size="S"
            isSelected={isInspectorActive}
            onChange={setInspectorOpen}
            aria-label={t('calendar.toolbar.toggleInspector')}
          >
            <LayoutIcon />
            <Text>{t('calendar.toolbar.inspector')}</Text>
          </ToggleButton>
        </div>
      </div>
    </section>
  );
}
