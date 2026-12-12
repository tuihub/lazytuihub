import { Component, createRef, type TouchEvent } from 'react';
import { DEFAULT_TIMELINE_SCROLL_TOP, periodKeyFor } from '../dateUtils';
import type {
  CalendarInfo,
  CalendarLayoutMode,
  CalendarOccurrenceItem,
  CalendarViewMode,
} from '../types';
import { CalendarGrid } from './CalendarGrid';
import { CalendarTimeline } from './CalendarTimeline';

interface StageProps {
  readonly viewMode: CalendarViewMode;
  readonly anchorDateKey: string;
  readonly layoutMode: CalendarLayoutMode;
  readonly occurrencesByDate: ReadonlyMap<string, readonly CalendarOccurrenceItem[]>;
  readonly calendarsByName: ReadonlyMap<string, CalendarInfo>;
  readonly canWrite: boolean;
  readonly onCreate: (dateKey: string, hour?: number) => void;
  readonly reducedMotion: boolean;
  readonly onSwipePeriod: (direction: -1 | 1) => void;
}

interface MarkerRect {
  readonly element: HTMLElement;
  readonly rect: DOMRect;
}

type StageMotion =
  | { readonly kind: 'step'; readonly direction: -1 | 1 }
  | {
      readonly kind: 'morph';
      readonly fromView: CalendarViewMode;
      readonly toView: CalendarViewMode;
      readonly before: Map<string, MarkerRect>;
      readonly focusMonth?: string;
    };

function isTimelineView(view: CalendarViewMode): boolean {
  return view === 'week' || view === 'day';
}

function collectMarkers(root: HTMLElement, focusMonth?: string): Map<string, MarkerRect> {
  const bounds = root.getBoundingClientRect();
  const marks = new Map<string, MarkerRect>();
  for (const element of root.querySelectorAll<HTMLElement>('[data-cal-mark]')) {
    const key = element.dataset.calMark;
    if (!key) {
      continue;
    }
    if (focusMonth && !key.startsWith(focusMonth)) {
      continue;
    }
    if (element.closest('[inert]')) {
      continue;
    }
    const rect = element.getBoundingClientRect();
    const isVisible = rect.bottom > bounds.top && rect.top < bounds.bottom;
    if (isVisible && rect.width > 0 && rect.height > 0) {
      marks.set(key, { element, rect });
    }
  }
  return marks;
}

function shouldSkipMotion(reducedMotion: boolean): boolean {
  if (reducedMotion) {
    return true;
  }
  return (
    typeof window !== 'undefined' &&
    typeof window.matchMedia === 'function' &&
    window.matchMedia('(prefers-reduced-motion: reduce)').matches
  );
}

// Reads live DOM geometry synchronously before React commits a view change,
// allowing smooth FLIP morphing even when interrupting an in-flight transition.
export class CalendarStageViewport extends Component<StageProps, unknown, StageMotion | null> {
  private readonly viewportRef = createRef<HTMLDivElement>();
  private readonly scrollPosition = { current: DEFAULT_TIMELINE_SCROLL_TOP };
  private activeAnimations: Animation[] = [];
  private touchStart: React.Touch | null = null;

  override getSnapshotBeforeUpdate(previous: StageProps): StageMotion | null {
    const { viewMode, anchorDateKey, reducedMotion } = this.props;
    const root = this.viewportRef.current;
    if (!root || shouldSkipMotion(reducedMotion)) {
      return null;
    }

    if (previous.viewMode === viewMode) {
      if (
        periodKeyFor(viewMode, previous.anchorDateKey) === periodKeyFor(viewMode, anchorDateKey)
      ) {
        return null;
      }
      return {
        kind: 'step',
        direction: anchorDateKey > previous.anchorDateKey ? 1 : -1,
      };
    }

    // Day <-> Week animates smoothly via CSS grid-template-columns inside CalendarTimeline.
    if (isTimelineView(viewMode) && isTimelineView(previous.viewMode)) {
      return null;
    }

    let focusMonth: string | undefined;
    if (previous.viewMode === 'year' && viewMode === 'month') {
      focusMonth = anchorDateKey.slice(0, 7);
    } else if (previous.viewMode === 'month' && viewMode === 'year') {
      focusMonth = previous.anchorDateKey.slice(0, 7);
    }

    return {
      kind: 'morph',
      fromView: previous.viewMode,
      toView: viewMode,
      before: collectMarkers(root, focusMonth),
      focusMonth,
    };
  }

  override componentDidUpdate(_previous: StageProps, _state: unknown, motion: StageMotion | null) {
    const root = this.viewportRef.current;
    if (!root || !motion) {
      return;
    }

    this.cancelAnimations();

    if (motion.kind === 'step') {
      const stageChild = root.firstElementChild;
      if (stageChild instanceof HTMLElement) {
        this.activeAnimations.push(
          stageChild.animate(
            [
              { transform: `translateX(${motion.direction * 7}%)`, opacity: 0.45 },
              { transform: 'none', opacity: 1 },
            ],
            { duration: 200, easing: 'cubic-bezier(0.22, 1, 0.36, 1)' },
          ),
        );
      }
      return;
    }

    const timing: KeyframeAnimationOptions = {
      duration: 320,
      easing: 'cubic-bezier(0.22, 0.7, 0.22, 1)',
    };
    const after = collectMarkers(root, motion.focusMonth);

    for (const [key, { element, rect }] of after) {
      const from = motion.before.get(key)?.rect;
      if (!from || from.width <= 0 || from.height <= 0 || rect.width <= 0 || rect.height <= 0) {
        continue;
      }

      const dx = from.left - rect.left + (from.width - rect.width) / 2;
      const dy = from.top - rect.top + (from.height - rect.height) / 2;
      const isSurface = element.classList.contains('lth-cal-month-surface');
      const isEvent = key.includes('/');
      const scale = isSurface
        ? `${from.width / rect.width}, ${from.height / rect.height}`
        : isEvent
          ? `${Math.min(1, from.width / rect.width)}`
          : `${from.height / rect.height}`;
      const zIndex = isSurface ? -1 : 5;

      this.activeAnimations.push(
        element.animate(
          [
            {
              transform: `translate(${dx}px, ${dy}px) scale(${scale})`,
              opacity: isEvent ? 0.65 : 1,
              zIndex,
            },
            { transform: 'none', opacity: 1, zIndex },
          ],
          timing,
        ),
      );
    }

    // Fade in surrounding non-shared chrome so entering grids or timelines never pop abruptly.
    if (isTimelineView(motion.toView)) {
      const timelineChrome = root.querySelectorAll<HTMLElement>(
        '.lth-cal-week-allday-row, .lth-cal-timeline-scroll',
      );
      for (const pane of timelineChrome) {
        this.activeAnimations.push(
          pane.animate([{ opacity: 0 }, { opacity: 1 }], {
            duration: 210,
            delay: 70,
            fill: 'backwards',
            easing: 'ease-out',
          }),
        );
      }
      return;
    }

    const enteringGroups = root.querySelectorAll<HTMLElement>(
      '.lth-cal-year-month-card, .lth-cal-month-cell, .lth-cal-year-month-card:has(.is-selected) > :is(.lth-cal-year-month-title, .lth-cal-year-weekdays)',
    );
    const activeMonth = motion.focusMonth ?? this.props.anchorDateKey.slice(0, 7);
    for (const group of enteringGroups) {
      const { calDay, calMonth } = group.dataset;
      if (calDay && motion.before.has(calDay)) {
        continue;
      }
      if (calMonth && calMonth === activeMonth) {
        continue;
      }
      this.activeAnimations.push(
        group.animate([{ opacity: 0 }, { opacity: 1 }], {
          duration: 200,
          delay: 120,
          fill: 'backwards',
          easing: 'ease-out',
        }),
      );
    }
  }

  override componentWillUnmount() {
    this.cancelAnimations();
  }

  private cancelAnimations() {
    for (const animation of this.activeAnimations) {
      animation.cancel();
    }
    this.activeAnimations = [];
  }

  private finishSwipe(event: TouchEvent) {
    const start = this.touchStart;
    this.touchStart = null;
    if (!start || event.changedTouches.length !== 1) {
      return;
    }
    const dx = event.changedTouches[0].clientX - start.clientX;
    const dy = event.changedTouches[0].clientY - start.clientY;
    if (Math.abs(dx) > 56 && Math.abs(dx) > 1.8 * Math.abs(dy)) {
      this.props.onSwipePeriod(dx < 0 ? 1 : -1);
    }
  }

  override render() {
    const {
      viewMode,
      layoutMode,
      anchorDateKey,
      occurrencesByDate,
      calendarsByName,
      canWrite,
      onCreate,
    } = this.props;

    const shared = {
      anchorDateKey,
      occurrencesByDate,
      isMobile: layoutMode === 'mobile',
      canWrite,
      onCreate,
    };

    return (
      <div
        className="lth-cal-stage-viewport"
        ref={this.viewportRef}
        onTouchStart={(event) => {
          this.touchStart = event.touches.length === 1 ? event.touches[0] : null;
        }}
        onTouchEnd={(event) => this.finishSwipe(event)}
        onTouchCancel={() => {
          this.touchStart = null;
        }}
      >
        {viewMode === 'day' || viewMode === 'week' ? (
          <CalendarTimeline {...shared} viewMode={viewMode} scrollPosition={this.scrollPosition} />
        ) : (
          <CalendarGrid {...shared} viewMode={viewMode} calendarsByName={calendarsByName} />
        )}
      </div>
    );
  }
}
