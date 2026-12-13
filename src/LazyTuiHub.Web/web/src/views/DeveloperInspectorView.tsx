import {
  ActionButton,
  Badge,
  Content,
  Heading,
  InlineAlert,
  Picker,
  PickerItem,
  ProgressCircle,
  SearchField,
  StatusLight,
  Text,
} from '@react-spectrum/s2';
import CheckmarkCircle from '@react-spectrum/s2/icons/CheckmarkCircle';
import ChevronDoubleLeft from '@react-spectrum/s2/icons/ChevronDoubleLeft';
import ChevronDoubleRight from '@react-spectrum/s2/icons/ChevronDoubleRight';
import Close from '@react-spectrum/s2/icons/Close';
import Layers from '@react-spectrum/s2/icons/Layers';
import Layout from '@react-spectrum/s2/icons/Layout';
import ListBulleted from '@react-spectrum/s2/icons/ListBulleted';
import OpenIn from '@react-spectrum/s2/icons/OpenIn';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useQuery } from '@tanstack/react-query';
import {
  type KeyboardEvent as ReactKeyboardEvent,
  type PointerEvent as ReactPointerEvent,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import {
  ActionExecutionForm,
  filterGroups,
  type OperationSessionState,
  useCapabilitiesQuery,
} from '../components/OperationsRunner';
import { useHostI18n } from '../i18n';
import { formatHostError } from '../services/apiClient';
import { inspectWorkflowCatalog } from '../services/controlApi';
import { appRouter, useAppLocation } from '../services/router';
import type {
  CapabilityGroup,
  WorkflowExecutionTrace,
  WorkflowNodeDescriptor,
  WorkflowOverview,
} from '../types/api';
import { WorkflowExecutionPanel, type WorkflowSessionState } from './DeveloperExecutionPanels';
import { WorkflowOutputSections, WorkflowTopologyCanvas } from './WorkflowTopologyCanvas';

interface DeveloperInspectorViewProps {
  clusterId: string;
  mode: 'workflows' | 'operations';
  canManageOperations?: boolean;
  routeWorkflow?: string;
  routeGroup?: string;
  routeAction?: string;
}

type CatalogFilter = 'all' | 'operations' | 'workflows';

type InspectorTarget =
  | { kind: 'workflow'; workflow: string }
  | { kind: 'operation'; group: string; action: string };

type LayoutBreakpoint = 'wide' | 'medium' | 'narrow';

const WIDE_MIN = 1040;
const MEDIUM_MIN = 720;
const DEFAULT_CATALOG_WIDTH = 272;
const MIN_CATALOG_WIDTH = 220;
const MAX_CATALOG_WIDTH = 380;
const DEFAULT_CONSOLE_WIDTH = 392;
const MIN_CONSOLE_WIDTH = 320;
const MAX_CONSOLE_WIDTH = 560;
const MIN_STAGE_WIDTH = 340;
const PANE_WIDTHS_STORAGE_KEY = 'lth:host:dev-pane-widths';

const centerState = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 12,
  height: 'full',
  padding: 32,
});

const errorAlertWrap = style({
  maxWidth: '[520px]',
  width: 'full',
});

const mutedText = style({
  font: 'body-sm',
  color: 'neutral-subdued',
});

const stageCardHeader = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
});

function readStoredPaneWidths(): { catalog: number; console: number } {
  try {
    const raw = window.localStorage.getItem(PANE_WIDTHS_STORAGE_KEY);
    if (!raw) {
      return { catalog: DEFAULT_CATALOG_WIDTH, console: DEFAULT_CONSOLE_WIDTH };
    }
    const parsed = JSON.parse(raw) as { catalog?: unknown; console?: unknown };
    const catalog =
      typeof parsed.catalog === 'number' && Number.isFinite(parsed.catalog)
        ? Math.min(MAX_CATALOG_WIDTH, Math.max(MIN_CATALOG_WIDTH, Math.round(parsed.catalog)))
        : DEFAULT_CATALOG_WIDTH;
    const consoleWidth =
      typeof parsed.console === 'number' && Number.isFinite(parsed.console)
        ? Math.min(MAX_CONSOLE_WIDTH, Math.max(MIN_CONSOLE_WIDTH, Math.round(parsed.console)))
        : DEFAULT_CONSOLE_WIDTH;
    return { catalog, console: consoleWidth };
  } catch {
    return { catalog: DEFAULT_CATALOG_WIDTH, console: DEFAULT_CONSOLE_WIDTH };
  }
}

function writeStoredPaneWidths(catalog: number, consoleWidth: number): void {
  try {
    window.localStorage.setItem(
      PANE_WIDTHS_STORAGE_KEY,
      JSON.stringify({ catalog, console: consoleWidth }),
    );
  } catch {
    // Ignore storage quota errors.
  }
}

function computeBreakpoint(width: number): LayoutBreakpoint {
  if (width >= WIDE_MIN) {
    return 'wide';
  }
  if (width >= MEDIUM_MIN) {
    return 'medium';
  }
  return 'narrow';
}

function targetHref(target: InspectorTarget): string {
  if (target.kind === 'workflow') {
    return `/workflows/${encodeURIComponent(target.workflow)}`;
  }
  return `/operations/${encodeURIComponent(target.group)}/${encodeURIComponent(target.action)}`;
}

function WorkbenchResizer({
  label,
  value,
  min,
  max,
  dragging,
  onDraggingChange,
  onChange,
  onReset,
}: {
  label: string;
  value: number;
  min: number;
  max: number;
  dragging: boolean;
  onDraggingChange: (dragging: boolean) => void;
  onChange: (next: number) => void;
  onReset: () => void;
}) {
  const cleanupRef = useRef<(() => void) | null>(null);

  useEffect(() => {
    return () => {
      cleanupRef.current?.();
    };
  }, []);

  const handlePointerDown = (event: ReactPointerEvent<HTMLDivElement>) => {
    if (event.button !== 0) {
      return;
    }
    event.preventDefault();
    cleanupRef.current?.();
    const startX = event.clientX;
    const startWidth = value;
    const maxAtStart = max;
    onDraggingChange(true);

    const finish = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', finish);
      window.removeEventListener('pointercancel', finish);
      cleanupRef.current = null;
      onDraggingChange(false);
    };

    const onMove = (moveEvent: PointerEvent) => {
      const next = Math.min(
        maxAtStart,
        Math.max(min, Math.round(startWidth + (moveEvent.clientX - startX))),
      );
      onChange(next);
    };

    cleanupRef.current = finish;
    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', finish);
    window.addEventListener('pointercancel', finish);
  };

  const handleKeyDown = (event: ReactKeyboardEvent<HTMLDivElement>) => {
    const step = event.shiftKey ? 24 : 12;
    if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
      event.preventDefault();
      const delta = event.key === 'ArrowRight' ? step : -step;
      onChange(Math.min(max, Math.max(min, value + delta)));
    } else if (event.key === 'Home') {
      event.preventDefault();
      onChange(min);
    } else if (event.key === 'End') {
      event.preventDefault();
      onChange(max);
    } else if (event.key === 'Enter' || event.key === 'Backspace' || event.key === 'Delete') {
      event.preventDefault();
      onReset();
    }
  };

  return (
    <div
      role="slider"
      tabIndex={0}
      aria-orientation="vertical"
      aria-label={label}
      aria-valuemin={min}
      aria-valuemax={max}
      aria-valuenow={value}
      className="lth-dev-resizer"
      data-dragging={dragging ? 'true' : undefined}
      onPointerDown={handlePointerDown}
      onDoubleClick={onReset}
      onKeyDown={handleKeyDown}
    />
  );
}

function DeveloperCatalogPane({
  search,
  onSearchChange,
  filter,
  onFilterChange,
  canManageOperations,
  workflows,
  groups,
  totalWorkflows,
  totalOperations,
  activeTarget,
  onSelect,
  onCloseDrawer,
}: {
  search: string;
  onSearchChange: (value: string) => void;
  filter: CatalogFilter;
  onFilterChange: (value: CatalogFilter) => void;
  canManageOperations: boolean;
  workflows: readonly WorkflowOverview[];
  groups: readonly CapabilityGroup[];
  totalWorkflows: number;
  totalOperations: number;
  activeTarget: InspectorTarget | null;
  onSelect: (target: InspectorTarget) => void;
  onCloseDrawer?: () => void;
}) {
  const { t } = useHostI18n();
  const showWorkflows = canManageOperations && (filter === 'all' || filter === 'workflows');
  const showOperations = !canManageOperations || filter === 'all' || filter === 'operations';
  const hasAnyMatches =
    (showWorkflows && workflows.length > 0) || (showOperations && groups.length > 0);

  return (
    <div className="lth-dev-catalog">
      <div className="lth-dev-catalog-top">
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            gap: 6,
          }}
        >
          <SearchField
            aria-label={t('developer.catalog.searchAria')}
            placeholder={t('developer.catalog.searchPlaceholder')}
            value={search}
            onChange={onSearchChange}
            styles={style({ width: 'full' })}
          />
          {onCloseDrawer ? (
            <ActionButton
              isQuiet
              size="S"
              aria-label={t('developer.catalog.closeDrawerAria')}
              onPress={onCloseDrawer}
            >
              <Close />
            </ActionButton>
          ) : null}
        </div>

        {canManageOperations ? (
          <fieldset className="lth-dev-filter-bar" aria-label={t('developer.catalog.filterAria')}>
            <button
              type="button"
              className={`lth-dev-filter-pill${filter === 'all' ? ' is-active' : ''}`}
              aria-pressed={filter === 'all'}
              onClick={() => onFilterChange('all')}
            >
              <span>{t('developer.catalog.filterAll')}</span>
              <span className="lth-dev-filter-count">{totalWorkflows + totalOperations}</span>
            </button>
            <button
              type="button"
              className={`lth-dev-filter-pill${filter === 'operations' ? ' is-active' : ''}`}
              aria-pressed={filter === 'operations'}
              onClick={() => onFilterChange('operations')}
            >
              <span>{t('developer.catalog.filterOperations')}</span>
              <span className="lth-dev-filter-count">{totalOperations}</span>
            </button>
            <button
              type="button"
              className={`lth-dev-filter-pill${filter === 'workflows' ? ' is-active' : ''}`}
              aria-pressed={filter === 'workflows'}
              onClick={() => onFilterChange('workflows')}
            >
              <span>{t('developer.catalog.filterWorkflows')}</span>
              <span className="lth-dev-filter-count">{totalWorkflows}</span>
            </button>
          </fieldset>
        ) : null}
      </div>

      <nav className="lth-dev-catalog-scroll" aria-label={t('developer.catalog.aria')}>
        {!hasAnyMatches ? <Text styles={mutedText}>{t('developer.catalog.empty')}</Text> : null}

        {showWorkflows && workflows.length > 0 ? (
          <div className="lth-cap-group">
            <div className="lth-cap-group-title">{t('developer.catalog.workflowsSection')}</div>
            {workflows.map((wf) => {
              const active =
                activeTarget?.kind === 'workflow' && activeTarget.workflow === wf.workflow;
              return (
                <button
                  key={wf.workflow}
                  type="button"
                  className={`lth-cap-item${active ? ' is-active' : ''}`}
                  onClick={() => onSelect({ kind: 'workflow', workflow: wf.workflow })}
                >
                  <div className="lth-cap-item-main">
                    <span className="lth-cap-item-name">{wf.workflow}</span>
                    <span className="lth-cap-item-desc">
                      {t('developer.catalog.workflowMeta', {
                        nodes: wf.definition.nodes.length,
                        inputs: wf.definition.inputs.length,
                      })}
                    </span>
                  </div>
                  <div className="lth-cap-item-badges">
                    {wf.problems.length > 0 ? (
                      <Badge size="S" variant="negative" fillStyle="subtle">
                        {wf.problems.length}
                      </Badge>
                    ) : null}
                  </div>
                </button>
              );
            })}
          </div>
        ) : null}

        {showOperations
          ? groups.map((group) => (
              <div key={group.group} className="lth-cap-group">
                <div className="lth-cap-group-title">{group.group}</div>
                {group.actions.map((action) => {
                  const active =
                    activeTarget?.kind === 'operation' &&
                    activeTarget.group === group.group &&
                    activeTarget.action === action.action;
                  return (
                    <button
                      key={`${group.group}:${action.action}`}
                      type="button"
                      className={`lth-cap-item${active ? ' is-active' : ''}`}
                      onClick={() =>
                        onSelect({
                          kind: 'operation',
                          group: group.group,
                          action: action.action,
                        })
                      }
                    >
                      <div className="lth-cap-item-main">
                        <span className="lth-cap-item-name">{action.action}</span>
                        {action.description ? (
                          <span className="lth-cap-item-desc">{action.description}</span>
                        ) : null}
                      </div>
                    </button>
                  );
                })}
              </div>
            ))
          : null}
      </nav>
    </div>
  );
}

function DeveloperTopologyStage({
  clusterId,
  descriptorsByType,
  activeWorkflow,
  activeOperationLabel,
  workflowSession,
  operationSession,
  selectedTraceIndex,
  onSelectTraceIndex,
  layoutRevision,
  onAutoLayout,
  onClearWorkflowOverlay,
  onInspectWorkflow,
  onCollapseStage,
}: {
  clusterId: string;
  descriptorsByType: ReadonlyMap<string, WorkflowNodeDescriptor>;
  activeWorkflow: WorkflowOverview | null;
  activeOperationLabel: string | null;
  workflowSession?: WorkflowSessionState;
  operationSession?: OperationSessionState;
  selectedTraceIndex: number;
  onSelectTraceIndex: (index: number) => void;
  layoutRevision: number;
  onAutoLayout: () => void;
  onClearWorkflowOverlay: () => void;
  onInspectWorkflow: (workflowName: string) => void;
  onCollapseStage: () => void;
}) {
  const { t } = useHostI18n();
  const [traceDrawerOpen, setTraceDrawerOpen] = useState(false);

  const traces: readonly WorkflowExecutionTrace[] = operationSession?.result?.workflowTraces ?? [];
  const safeTraceIndex = Math.min(selectedTraceIndex, Math.max(0, traces.length - 1));
  const activeTrace = traces[safeTraceIndex] ?? null;

  const tracePickerItems = useMemo(() => {
    const counts = new Map<string, number>();
    return traces.map((trace, position) => {
      const seen = (counts.get(trace.workflow) ?? 0) + 1;
      counts.set(trace.workflow, seen);
      return {
        id: String(position),
        key: `${trace.workflow}#${seen}`,
        label: `#${position + 1} ${trace.workflow}`,
      };
    });
  }, [traces]);

  if (activeWorkflow) {
    const progress = workflowSession?.result?.progress;
    const hasRuntime = Boolean(progress && progress.length > 0);
    return (
      <section className="lth-dev-stage" aria-label={t('developer.stage.aria')}>
        <div className="lth-dev-stage-bar">
          <div className="lth-dev-stage-bar-group">
            <Layers />
            <Badge variant="informative" fillStyle="subtle">
              {activeWorkflow.workflow}
            </Badge>
            <Text styles={mutedText}>
              {t('developer.stage.graphCounts', {
                nodes: activeWorkflow.definition.nodes.length,
                edges: activeWorkflow.definition.connections.length,
              })}
            </Text>
            {hasRuntime ? (
              <StatusLight variant="positive" size="S">
                {t('developer.stage.runtimeOverlaid')}
              </StatusLight>
            ) : null}
          </div>

          <div className="lth-dev-stage-bar-group">
            {hasRuntime ? (
              <ActionButton isQuiet size="S" onPress={onClearWorkflowOverlay}>
                <Text>{t('developer.stage.clearOverlay')}</Text>
              </ActionButton>
            ) : null}
            <ActionButton
              isQuiet
              size="S"
              onPress={onAutoLayout}
              isDisabled={activeWorkflow.definition.nodes.length === 0}
              aria-label={t('workflows.autoLayoutAria')}
            >
              <Layout />
              <Text>{t('workflows.autoLayoutLabel')}</Text>
            </ActionButton>
          </div>
        </div>

        <div className="lth-dev-stage-canvas">
          <WorkflowTopologyCanvas
            workflow={activeWorkflow}
            descriptorsByType={descriptorsByType}
            clusterId={clusterId}
            layoutRevision={layoutRevision}
            progress={progress}
          />
        </div>
      </section>
    );
  }

  if (activeTrace) {
    return (
      <section className="lth-dev-stage" aria-label={t('developer.stage.aria')}>
        <div className="lth-dev-stage-bar">
          <div className="lth-dev-stage-bar-group">
            <Layers />
            <Heading level={4} styles={style({ margin: 0, font: 'heading-2xs' })}>
              {t('developer.trace.heading')}
            </Heading>
            <Badge variant="informative" fillStyle="subtle">
              {activeTrace.workflow}
            </Badge>
            <StatusLight variant="positive" size="S">
              {t('developer.stage.runtimeOverlaid')}
            </StatusLight>
          </div>

          <div className="lth-dev-stage-bar-group">
            {tracePickerItems.length > 1 ? (
              <Picker
                aria-label={t('developer.trace.pickerAria')}
                selectedKey={String(safeTraceIndex)}
                onSelectionChange={(key) => {
                  const parsed = Number(key);
                  if (Number.isInteger(parsed) && parsed >= 0) {
                    onSelectTraceIndex(parsed);
                  }
                }}
                styles={style({ minWidth: '[180px]' })}
              >
                {tracePickerItems.map((item) => (
                  <PickerItem key={item.key} id={item.id} textValue={item.label}>
                    {item.label}
                  </PickerItem>
                ))}
              </Picker>
            ) : null}

            <ActionButton isQuiet size="S" onPress={() => setTraceDrawerOpen((open) => !open)}>
              <Text>
                {traceDrawerOpen
                  ? t('developer.stage.hideTraceDetails')
                  : t('developer.stage.showTraceDetails')}
              </Text>
            </ActionButton>

            <ActionButton isQuiet size="S" onPress={() => onInspectWorkflow(activeTrace.workflow)}>
              <OpenIn />
              <Text>{t('developer.trace.openInWorkflows')}</Text>
            </ActionButton>

            <ActionButton
              isQuiet
              size="S"
              onPress={onAutoLayout}
              aria-label={t('workflows.autoLayoutAria')}
            >
              <Layout />
              <Text>{t('workflows.autoLayoutLabel')}</Text>
            </ActionButton>
          </div>
        </div>

        <div className="lth-dev-stage-canvas">
          <WorkflowTopologyCanvas
            workflow={activeTrace.overview}
            descriptorsByType={descriptorsByType}
            clusterId={clusterId}
            layoutRevision={layoutRevision}
            progress={activeTrace.progress}
            showMiniMap={false}
          />
        </div>

        {traceDrawerOpen ? (
          <div className="lth-dev-stage-drawer">
            <WorkflowOutputSections progress={activeTrace.progress} outputs={activeTrace.outputs} />
          </div>
        ) : null}
      </section>
    );
  }

  const executedWithoutWorkflow = Boolean(operationSession?.result && traces.length === 0);

  return (
    <section className="lth-dev-stage" aria-label={t('developer.stage.aria')}>
      <div className="lth-dev-stage-empty">
        <div className="lth-dev-stage-card">
          <div className={stageCardHeader}>
            {executedWithoutWorkflow ? <CheckmarkCircle /> : <Layers />}
            <Heading level={3} styles={style({ margin: 0, font: 'heading-xs' })}>
              {executedWithoutWorkflow
                ? t('developer.stage.localOnlyTitle')
                : t('developer.stage.standbyTitle')}
            </Heading>
          </div>

          <Text styles={mutedText}>
            {executedWithoutWorkflow
              ? t('developer.stage.localOnlyBody', {
                  target: activeOperationLabel ?? '',
                })
              : t('developer.stage.standbyBody', {
                  target: activeOperationLabel ?? '',
                })}
          </Text>

          {executedWithoutWorkflow ? (
            <ActionButton isQuiet size="S" onPress={onCollapseStage}>
              <ChevronDoubleRight />
              <Text>{t('developer.stage.collapseCanvas')}</Text>
            </ActionButton>
          ) : null}
        </div>
      </div>
    </section>
  );
}

export function DeveloperInspectorView({
  clusterId,
  mode,
  canManageOperations = true,
  routeWorkflow,
  routeGroup,
  routeAction,
}: DeveloperInspectorViewProps) {
  const { locale, t } = useHostI18n();
  const location = useAppLocation();
  const workbenchRef = useRef<HTMLDivElement | null>(null);

  const capabilitiesQuery = useCapabilitiesQuery(true);
  const workflowsQuery = useQuery({
    queryKey: ['host-workflows'],
    queryFn: inspectWorkflowCatalog,
    enabled: canManageOperations,
    retry: false,
  });

  const [containerWidth, setContainerWidth] = useState<number>(() =>
    Math.max(360, Math.round(window.innerWidth - 244)),
  );
  const [catalogOpen, setCatalogOpen] = useState(true);
  const [catalogDrawerOpen, setCatalogDrawerOpen] = useState(false);
  const [stageCollapsed, setStageCollapsed] = useState(false);
  const [paneWidths, setPaneWidths] = useState<{ catalog: number; console: number }>(() =>
    readStoredPaneWidths(),
  );
  const [activeResizePane, setActiveResizePane] = useState<'catalog' | 'console' | null>(null);

  const [search, setSearch] = useState('');
  const [filter, setFilter] = useState<CatalogFilter>('all');
  const [layoutRevision, setLayoutRevision] = useState(0);

  const [opSessions, setOpSessions] = useState<Record<string, OperationSessionState>>({});
  const [wfSessions, setWfSessions] = useState<Record<string, WorkflowSessionState>>({});
  const [traceIndexByOp, setTraceIndexByOp] = useState<Record<string, number>>({});

  const breakpoint = computeBreakpoint(containerWidth);

  useEffect(() => {
    const element = workbenchRef.current;
    if (!element) {
      return;
    }
    const updateWidth = (width: number) => {
      if (width > 0) {
        setContainerWidth(Math.round(width));
      }
    };
    updateWidth(element.getBoundingClientRect().width);
    if (typeof ResizeObserver === 'undefined') {
      return;
    }
    const observer = new ResizeObserver((entries) => {
      for (const entry of entries) {
        updateWidth(entry.contentRect.width);
      }
    });
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  useEffect(() => {
    if (breakpoint === 'wide' && catalogDrawerOpen) {
      setCatalogDrawerOpen(false);
    }
  }, [breakpoint, catalogDrawerOpen]);

  const params = useMemo(() => new URLSearchParams(location.search), [location.search]);
  const urlWorkflow = routeWorkflow ?? params.get('workflow');
  const urlGroup = routeGroup ?? params.get('group');
  const urlAction = routeAction ?? params.get('action');

  const workflows = canManageOperations ? (workflowsQuery.data?.workflows ?? []) : [];
  const allGroups = capabilitiesQuery.data?.groups ?? [];
  const totalOperations = useMemo(
    () => allGroups.reduce((sum, group) => sum + group.actions.length, 0),
    [allGroups],
  );

  const descriptorsByType = useMemo(() => {
    const map = new Map<string, WorkflowNodeDescriptor>();
    for (const descriptor of workflowsQuery.data?.nodes ?? []) {
      map.set(descriptor.type, descriptor);
    }
    return map;
  }, [workflowsQuery.data?.nodes]);

  const activeTarget = useMemo<InspectorTarget | null>(() => {
    if (mode === 'operations' && urlGroup && urlAction) {
      const group = allGroups.find((item) => item.group === urlGroup);
      if (group?.actions.some((item) => item.action === urlAction)) {
        return { kind: 'operation', group: urlGroup, action: urlAction };
      }
    }
    if (mode === 'workflows' && urlWorkflow) {
      if (workflows.some((wf) => wf.workflow === urlWorkflow)) {
        return { kind: 'workflow', workflow: urlWorkflow };
      }
    }
    if (mode === 'operations') {
      const firstGroup = allGroups.find((group) => group.actions.length > 0);
      if (firstGroup) {
        return { kind: 'operation', group: firstGroup.group, action: firstGroup.actions[0].action };
      }
      if (workflows.length > 0) {
        return { kind: 'workflow', workflow: workflows[0].workflow };
      }
      return null;
    }
    if (workflows.length > 0) {
      return { kind: 'workflow', workflow: workflows[0].workflow };
    }
    const firstGroup = allGroups.find((group) => group.actions.length > 0);
    if (firstGroup) {
      return { kind: 'operation', group: firstGroup.group, action: firstGroup.actions[0].action };
    }
    return null;
  }, [allGroups, mode, urlAction, urlGroup, urlWorkflow, workflows]);

  const filteredWorkflows = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) {
      return workflows;
    }
    return workflows.filter(
      (wf) =>
        wf.workflow.toLowerCase().includes(q) ||
        wf.definition.nodes.some(
          (node) => node.id.toLowerCase().includes(q) || node.type.toLowerCase().includes(q),
        ),
    );
  }, [search, workflows]);

  const filteredGroups = useMemo(
    () => filterGroups(capabilitiesQuery.data, search),
    [capabilitiesQuery.data, search],
  );

  const selectedWorkflow = useMemo(() => {
    if (activeTarget?.kind !== 'workflow') {
      return null;
    }
    return workflows.find((wf) => wf.workflow === activeTarget.workflow) ?? null;
  }, [activeTarget, workflows]);

  const selectedAction = useMemo(() => {
    if (activeTarget?.kind !== 'operation') {
      return null;
    }
    const group = allGroups.find((item) => item.group === activeTarget.group);
    const action = group?.actions.find((item) => item.action === activeTarget.action);
    return group && action ? { group: group.group, action } : null;
  }, [activeTarget, allGroups]);

  const handleSelectTarget = (target: InspectorTarget) => {
    setLayoutRevision(0);
    setCatalogDrawerOpen(false);
    if (target.kind === 'workflow') {
      setStageCollapsed(false);
    }
    appRouter.navigate(targetHref(target));
  };

  // Canonicalize bare /workflows, /operations, or legacy query URLs to explicit sub-routes.
  useEffect(() => {
    if (
      capabilitiesQuery.isLoading ||
      (canManageOperations && workflowsQuery.isLoading) ||
      !activeTarget
    ) {
      return;
    }
    const expected = targetHref(activeTarget);
    const current = `${location.pathname}${location.search}`;
    if (current !== expected) {
      appRouter.navigate(expected, { replace: true });
    }
  }, [
    activeTarget,
    canManageOperations,
    capabilitiesQuery.isLoading,
    location.pathname,
    location.search,
    workflowsQuery.isLoading,
  ]);

  const opKey = selectedAction ? `${selectedAction.group}:${selectedAction.action.action}` : null;
  const activeOpSession = opKey ? opSessions[opKey] : undefined;
  const activeWfSession = selectedWorkflow ? wfSessions[selectedWorkflow.workflow] : undefined;

  // Compute clamped desktop pane widths so the right topology stage always keeps usable room.
  const effectiveCatalogWidth = breakpoint === 'wide' && catalogOpen ? paneWidths.catalog : 0;
  const maxConsoleAllowed = stageCollapsed
    ? MAX_CONSOLE_WIDTH
    : Math.max(
        MIN_CONSOLE_WIDTH,
        Math.min(MAX_CONSOLE_WIDTH, containerWidth - effectiveCatalogWidth - MIN_STAGE_WIDTH),
      );
  const effectiveConsoleWidth =
    breakpoint === 'narrow'
      ? containerWidth
      : Math.min(maxConsoleAllowed, Math.max(MIN_CONSOLE_WIDTH, paneWidths.console));

  const updateCatalogWidth = (next: number) => {
    const clamped = Math.min(MAX_CATALOG_WIDTH, Math.max(MIN_CATALOG_WIDTH, next));
    setPaneWidths((prev) => {
      writeStoredPaneWidths(clamped, prev.console);
      return { ...prev, catalog: clamped };
    });
  };

  const updateConsoleWidth = (next: number) => {
    const clamped = Math.min(MAX_CONSOLE_WIDTH, Math.max(MIN_CONSOLE_WIDTH, next));
    setPaneWidths((prev) => {
      writeStoredPaneWidths(prev.catalog, clamped);
      return { ...prev, console: clamped };
    });
  };

  const isLoading =
    capabilitiesQuery.isLoading || (canManageOperations && workflowsQuery.isLoading);
  const loadError = capabilitiesQuery.isError
    ? capabilitiesQuery.error
    : canManageOperations && workflowsQuery.isError
      ? workflowsQuery.error
      : null;

  const isRefreshing =
    capabilitiesQuery.isFetching || (canManageOperations && workflowsQuery.isFetching);
  const handleRefreshAll = () => {
    void capabilitiesQuery.refetch();
    if (canManageOperations) {
      void workflowsQuery.refetch();
    }
  };

  const showRightStage = breakpoint === 'narrow' || !stageCollapsed;

  return (
    <div
      ref={workbenchRef}
      className={`lth-dev-workbench${breakpoint === 'narrow' ? ' is-narrow' : ''}`}
    >
      <header className="lth-dev-ribbon">
        <div className="lth-dev-ribbon-left">
          <ActionButton
            isQuiet
            size="S"
            aria-label={t('developer.ribbon.toggleCatalogAria')}
            onPress={() => {
              if (breakpoint === 'wide') {
                setCatalogOpen((open) => !open);
              } else {
                setCatalogDrawerOpen((open) => !open);
              }
            }}
          >
            <ListBulleted />
          </ActionButton>

          <span className="lth-dev-ribbon-title">
            <Layers />
            <span>{t('developer.title')}</span>
          </span>

          {activeTarget ? (
            <>
              <span className="lth-dev-ribbon-sep" aria-hidden="true">
                /
              </span>
              <span className="lth-dev-ribbon-target">
                <Badge
                  size="S"
                  variant={activeTarget.kind === 'workflow' ? 'informative' : 'neutral'}
                  fillStyle="subtle"
                >
                  {activeTarget.kind === 'workflow'
                    ? t('globalSearch.category.workflow')
                    : activeTarget.group}
                </Badge>
                <span className="lth-dev-ribbon-target-name">
                  {activeTarget.kind === 'workflow' ? activeTarget.workflow : activeTarget.action}
                </span>
              </span>
            </>
          ) : null}
        </div>

        <div className="lth-dev-ribbon-right">
          <ActionButton
            isQuiet
            size="S"
            onPress={handleRefreshAll}
            isDisabled={isRefreshing}
            aria-label={t('common.refresh')}
          >
            <Refresh />
          </ActionButton>

          {breakpoint !== 'narrow' ? (
            <ActionButton
              isQuiet
              size="S"
              aria-label={
                stageCollapsed
                  ? t('developer.ribbon.expandCanvasAria')
                  : t('developer.ribbon.collapseCanvasAria')
              }
              onPress={() => setStageCollapsed((collapsed) => !collapsed)}
            >
              {stageCollapsed ? <ChevronDoubleLeft /> : <ChevronDoubleRight />}
              <Text>
                {stageCollapsed
                  ? t('developer.ribbon.showCanvas')
                  : t('developer.ribbon.hideCanvas')}
              </Text>
            </ActionButton>
          ) : null}
        </div>
      </header>

      {isLoading ? (
        <div className={centerState}>
          <ProgressCircle aria-label={t('shell.loading.developerAria')} isIndeterminate />
          <Text>{t('shell.loading.developerText')}</Text>
        </div>
      ) : loadError ? (
        <div className={centerState}>
          <div className={errorAlertWrap}>
            <InlineAlert variant="negative">
              <Heading>{t('developer.loadFailedHeading')}</Heading>
              <Content>
                {formatHostError(loadError, t, t('developer.loadFailedFallback'), locale)}
              </Content>
            </InlineAlert>
          </div>
        </div>
      ) : (
        <div className="lth-dev-body">
          {breakpoint === 'wide' ? (
            <>
              <aside
                className={`lth-dev-catalog-slot${!catalogOpen ? ' is-collapsed' : ''}${activeResizePane === 'catalog' ? ' is-dragging' : ''}`}
                style={{ width: effectiveCatalogWidth }}
                aria-hidden={!catalogOpen || undefined}
              >
                <div style={{ width: paneWidths.catalog, height: '100%' }}>
                  <DeveloperCatalogPane
                    search={search}
                    onSearchChange={setSearch}
                    filter={filter}
                    onFilterChange={setFilter}
                    canManageOperations={canManageOperations}
                    workflows={filteredWorkflows}
                    groups={filteredGroups}
                    totalWorkflows={workflows.length}
                    totalOperations={totalOperations}
                    activeTarget={activeTarget}
                    onSelect={handleSelectTarget}
                  />
                </div>
              </aside>
              {catalogOpen ? (
                <WorkbenchResizer
                  label={t('developer.resizer.catalogAria')}
                  value={paneWidths.catalog}
                  min={MIN_CATALOG_WIDTH}
                  max={MAX_CATALOG_WIDTH}
                  dragging={activeResizePane === 'catalog'}
                  onDraggingChange={(dragging) => setActiveResizePane(dragging ? 'catalog' : null)}
                  onChange={updateCatalogWidth}
                  onReset={() => updateCatalogWidth(DEFAULT_CATALOG_WIDTH)}
                />
              ) : null}
            </>
          ) : catalogDrawerOpen ? (
            <>
              <button
                type="button"
                className="lth-dev-drawer-backdrop"
                aria-label={t('developer.catalog.closeDrawerAria')}
                onClick={() => setCatalogDrawerOpen(false)}
              />
              <aside className="lth-dev-catalog-drawer">
                <DeveloperCatalogPane
                  search={search}
                  onSearchChange={setSearch}
                  filter={filter}
                  onFilterChange={setFilter}
                  canManageOperations={canManageOperations}
                  workflows={filteredWorkflows}
                  groups={filteredGroups}
                  totalWorkflows={workflows.length}
                  totalOperations={totalOperations}
                  activeTarget={activeTarget}
                  onSelect={handleSelectTarget}
                  onCloseDrawer={() => setCatalogDrawerOpen(false)}
                />
              </aside>
            </>
          ) : null}

          <section
            className={`lth-dev-console${!showRightStage ? ' is-full-width' : ''}`}
            style={
              breakpoint !== 'narrow' && showRightStage
                ? { width: effectiveConsoleWidth }
                : undefined
            }
            aria-label={t('developer.console.aria')}
          >
            {selectedWorkflow ? (
              <WorkflowExecutionPanel
                key={`wf:${selectedWorkflow.workflow}`}
                workflow={selectedWorkflow}
                descriptorsByType={descriptorsByType}
                savedState={activeWfSession}
                onStateChange={(next) => {
                  setWfSessions((prev) => ({ ...prev, [selectedWorkflow.workflow]: next }));
                  if (next.result) {
                    setStageCollapsed(false);
                  }
                }}
              />
            ) : selectedAction && opKey ? (
              <ActionExecutionForm
                key={`op:${opKey}`}
                selected={selectedAction}
                savedState={activeOpSession}
                onStateChange={(next) => {
                  setOpSessions((prev) => ({ ...prev, [opKey]: next }));
                  if (next.result && next.result.workflowTraces.length > 0) {
                    setTraceIndexByOp((prev) => ({ ...prev, [opKey]: 0 }));
                    setStageCollapsed(false);
                  }
                }}
              />
            ) : (
              <div className={centerState}>
                <Text styles={mutedText}>{t('developer.console.empty')}</Text>
              </div>
            )}
          </section>

          {breakpoint !== 'narrow' && showRightStage ? (
            <WorkbenchResizer
              label={t('developer.resizer.consoleAria')}
              value={effectiveConsoleWidth}
              min={MIN_CONSOLE_WIDTH}
              max={maxConsoleAllowed}
              dragging={activeResizePane === 'console'}
              onDraggingChange={(dragging) => setActiveResizePane(dragging ? 'console' : null)}
              onChange={updateConsoleWidth}
              onReset={() => updateConsoleWidth(DEFAULT_CONSOLE_WIDTH)}
            />
          ) : null}

          {showRightStage ? (
            <DeveloperTopologyStage
              clusterId={clusterId}
              descriptorsByType={descriptorsByType}
              activeWorkflow={selectedWorkflow}
              activeOperationLabel={
                selectedAction ? `${selectedAction.group}.${selectedAction.action.action}` : null
              }
              workflowSession={activeWfSession}
              operationSession={activeOpSession}
              selectedTraceIndex={opKey ? (traceIndexByOp[opKey] ?? 0) : 0}
              onSelectTraceIndex={(idx) => {
                if (opKey) {
                  setTraceIndexByOp((prev) => ({ ...prev, [opKey]: idx }));
                }
              }}
              layoutRevision={layoutRevision}
              onAutoLayout={() => setLayoutRevision((rev) => rev + 1)}
              onClearWorkflowOverlay={() => {
                if (!selectedWorkflow) {
                  return;
                }
                setWfSessions((prev) => {
                  const existing = prev[selectedWorkflow.workflow];
                  if (!existing) {
                    return prev;
                  }
                  return {
                    ...prev,
                    [selectedWorkflow.workflow]: { ...existing, result: null, error: null },
                  };
                });
              }}
              onInspectWorkflow={(workflowName) =>
                handleSelectTarget({ kind: 'workflow', workflow: workflowName })
              }
              onCollapseStage={() => setStageCollapsed(true)}
            />
          ) : null}
        </div>
      )}
    </div>
  );
}
