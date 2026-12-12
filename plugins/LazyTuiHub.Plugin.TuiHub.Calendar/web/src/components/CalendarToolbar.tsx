import {
  ActionButton,
  Button,
  Picker,
  PickerItem,
  SearchField,
  SegmentedControl,
  SegmentedControlItem,
  Text,
  ToggleButton,
} from '@react-spectrum/s2';
import AddIcon from '@react-spectrum/s2/icons/Add';
import ChevronLeftIcon from '@react-spectrum/s2/icons/ChevronLeft';
import ChevronRightIcon from '@react-spectrum/s2/icons/ChevronRight';
import LayoutIcon from '@react-spectrum/s2/icons/Layout';
import ListBulletedIcon from '@react-spectrum/s2/icons/ListBulleted';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { formatRangeHeading } from '../dateUtils';
import { useCalendarI18n } from '../i18n';
import { useCalendarStore } from '../store';
import type { CalendarViewMode, ImportanceFilterMode, SemanticFilterMode } from '../types';

interface CalendarToolbarProps {
  readonly canWrite: boolean;
  readonly onNewEvent: () => void;
}

const searchStyle = style({
  width: 210,
  minWidth: 150,
  flexShrink: 1,
});

const filterPickerStyle = style({
  width: 164,
  flexShrink: 0,
});

export function CalendarToolbar({ canWrite, onNewEvent }: CalendarToolbarProps) {
  const { locale, t } = useCalendarI18n();
  const viewMode = useCalendarStore((s) => s.viewMode);
  const anchorDateKey = useCalendarStore((s) => s.anchorDateKey);
  const semanticFilter = useCalendarStore((s) => s.semanticFilter);
  const importanceFilter = useCalendarStore((s) => s.importanceFilter);
  const searchQuery = useCalendarStore((s) => s.searchQuery);
  const sidebarOpen = useCalendarStore((s) => s.sidebarOpen);
  const inspectorOpen = useCalendarStore((s) => s.inspectorOpen);

  const setViewMode = useCalendarStore((s) => s.setViewMode);
  const goToToday = useCalendarStore((s) => s.goToToday);
  const stepPeriod = useCalendarStore((s) => s.stepPeriod);
  const setSemanticFilter = useCalendarStore((s) => s.setSemanticFilter);
  const setImportanceFilter = useCalendarStore((s) => s.setImportanceFilter);
  const setSearchQuery = useCalendarStore((s) => s.setSearchQuery);
  const toggleSidebar = useCalendarStore((s) => s.toggleSidebar);
  const setInspectorOpen = useCalendarStore((s) => s.setInspectorOpen);

  const rangeHeading = formatRangeHeading(anchorDateKey, viewMode, locale);

  return (
    <section className="lth-cal-toolbar" aria-label={t('calendar.toolbar.ariaLabel')}>
      <div className="lth-cal-toolbar-row">
        <div className="lth-cal-toolbar-nav">
          <ActionButton
            isQuiet
            size="S"
            aria-label={t('calendar.toolbar.toggleSidebar')}
            aria-pressed={sidebarOpen}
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
          <SegmentedControl
            aria-label={t('calendar.toolbar.viewSwitcherAria')}
            selectedKey={viewMode}
            onSelectionChange={(key) => setViewMode(String(key) as CalendarViewMode)}
          >
            <SegmentedControlItem id="day">{t('calendar.toolbar.viewDay')}</SegmentedControlItem>
            <SegmentedControlItem id="week">{t('calendar.toolbar.viewWeek')}</SegmentedControlItem>
            <SegmentedControlItem id="month">
              {t('calendar.toolbar.viewMonth')}
            </SegmentedControlItem>
            <SegmentedControlItem id="year">{t('calendar.toolbar.viewYear')}</SegmentedControlItem>
          </SegmentedControl>

          {canWrite ? (
            <Button variant="accent" size="S" onPress={onNewEvent}>
              <AddIcon />
              <Text>{t('calendar.toolbar.newEvent')}</Text>
            </Button>
          ) : null}

          <ToggleButton
            size="S"
            isSelected={inspectorOpen}
            onChange={setInspectorOpen}
            aria-label={t('calendar.toolbar.toggleInspector')}
          >
            <LayoutIcon />
            <Text>{t('calendar.toolbar.inspector')}</Text>
          </ToggleButton>
        </div>
      </div>

      <div className="lth-cal-toolbar-filters">
        <SearchField
          aria-label={t('calendar.toolbar.searchAria')}
          placeholder={t('calendar.toolbar.searchPlaceholder')}
          size="S"
          value={searchQuery}
          onChange={setSearchQuery}
          styles={searchStyle}
        />

        <Picker
          aria-label={t('calendar.toolbar.semanticFilterAria')}
          size="S"
          selectedKey={semanticFilter}
          onSelectionChange={(key) => {
            if (key) {
              setSemanticFilter(String(key) as SemanticFilterMode);
            }
          }}
          styles={filterPickerStyle}
        >
          <PickerItem id="all">{t('calendar.toolbar.semanticAll')}</PickerItem>
          <PickerItem id="schedules">{t('calendar.toolbar.semanticSchedules')}</PickerItem>
          <PickerItem id="chronicle">{t('calendar.toolbar.semanticChronicle')}</PickerItem>
        </Picker>

        <Picker
          aria-label={t('calendar.toolbar.importanceFilterAria')}
          size="S"
          selectedKey={importanceFilter}
          onSelectionChange={(key) => {
            if (key) {
              setImportanceFilter(String(key) as ImportanceFilterMode);
            }
          }}
          styles={filterPickerStyle}
        >
          <PickerItem id="all">{t('calendar.toolbar.importanceAll')}</PickerItem>
          <PickerItem id="NORMAL">{t('calendar.toolbar.importanceNormal')}</PickerItem>
          <PickerItem id="HIGH">{t('calendar.toolbar.importanceHigh')}</PickerItem>
          <PickerItem id="LANDMARK">{t('calendar.toolbar.importanceLandmark')}</PickerItem>
        </Picker>
      </div>
    </section>
  );
}
