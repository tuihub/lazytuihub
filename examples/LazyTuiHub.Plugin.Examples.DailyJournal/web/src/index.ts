import type {
  PluginApiError,
  PluginMountContext,
  PluginMountHandle,
} from '@lazytuihub/plugin-contract';
import './style.css';

interface JournalActivityDto {
  readonly source: string;
  readonly title: string;
  readonly detail: string;
  readonly resourceUri: string;
  readonly occurredAt: string | null;
}

interface JournalEntryDto {
  readonly date: string;
  readonly title: string;
  readonly summary: string;
  readonly model: string;
  readonly usedLlm: boolean;
  readonly activities: readonly JournalActivityDto[];
  readonly updatedAt: string;
  readonly resourceUri: string;
}

interface ListEntriesResponse {
  readonly entries: readonly JournalEntryDto[];
}

interface Messages {
  readonly heading: string;
  readonly generate: string;
  readonly generating: string;
  readonly shortcutHint: string;
  readonly emptyList: string;
  readonly emptyDetailTitle: string;
  readonly emptyDetailBody: string;
  readonly summarySection: string;
  readonly activitiesSection: string;
  readonly noActivities: string;
  readonly openInWorkspace: string;
  readonly badgeLlm: string;
  readonly badgeFallback: string;
  readonly activityCount: (count: number) => string;
  readonly generatedTitle: string;
  readonly failedTitle: string;
  readonly sourceCalendar: string;
  readonly sourceArticles: string;
}

const MESSAGES: Record<'en-US' | 'zh-CN', Messages> = {
  'en-US': {
    heading: 'Daily Journal',
    generate: 'Generate / Refresh',
    generating: 'Generating...',
    shortcutHint: 'Shortcut: Ctrl/Cmd + Enter',
    emptyList: 'No journal entries yet.',
    emptyDetailTitle: 'Select or generate a daily journal',
    emptyDetailBody:
      'Pick a UTC date on the left and click Generate to collect calendar events and articles into a daily note.',
    summarySection: 'Summary',
    activitiesSection: 'Collected Activities',
    noActivities: 'No peer plugin activities were collected for this day.',
    openInWorkspace: 'Open in workspace',
    badgeLlm: 'OpenRouter LLM',
    badgeFallback: 'Fallback template',
    activityCount: (count) => `${count} ${count === 1 ? 'activity' : 'activities'}`,
    generatedTitle: 'Daily journal updated',
    failedTitle: 'Journal request failed',
    sourceCalendar: 'Calendar',
    sourceArticles: 'Articles',
  },
  'zh-CN': {
    heading: '每日总结',
    generate: '生成 / 刷新',
    generating: '正在生成...',
    shortcutHint: '快捷键：Ctrl/Cmd + Enter',
    emptyList: '还没有日记条目。',
    emptyDetailTitle: '选择或生成一篇每日总结',
    emptyDetailBody: '在左侧选择 UTC 日期并点击生成，汇总当天的日历日程与文章动态。',
    summarySection: '摘要',
    activitiesSection: '采集到的动态',
    noActivities: '这一天没有从其他插件采集到动态。',
    openInWorkspace: '在工作区打开',
    badgeLlm: 'OpenRouter 模型',
    badgeFallback: '本地模板回退',
    activityCount: (count) => `${count} 条动态`,
    generatedTitle: '每日总结已更新',
    failedTitle: '每日总结请求失败',
    sourceCalendar: '日历',
    sourceArticles: '文章',
  },
};

const DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;
const DRAFT_DATE_STORAGE_KEY = 'draftDate';

function resolveMessages(locale: string): Messages {
  return locale.toLowerCase().startsWith('zh') ? MESSAGES['zh-CN'] : MESSAGES['en-US'];
}

function todayUtcDate(): string {
  return new Date().toISOString().slice(0, 10);
}

function parseRouteDate(subPath: string): string | null {
  const match = /^\/?entries\/(\d{4}-\d{2}-\d{2})\/?$/.exec(subPath.trim());
  return match ? match[1] : null;
}

function formatSourceLabel(source: string, messages: Messages): string {
  if (source === 'calendar') return messages.sourceCalendar;
  if (source === 'articles') return messages.sourceArticles;
  return source;
}

function describeError(error: unknown): string {
  if (error && typeof error === 'object' && 'message' in error) {
    return String((error as PluginApiError).message);
  }
  return String(error);
}

export function mount(container: HTMLElement, context: PluginMountContext): PluginMountHandle {
  const root = document.createElement('div');
  root.className = 'lth-journal-root';

  const sidebar = document.createElement('aside');
  sidebar.className = 'lth-journal-sidebar';

  const sidebarHeader = document.createElement('div');
  sidebarHeader.className = 'lth-journal-sidebar-header';

  const brand = document.createElement('h1');
  brand.className = 'lth-journal-brand';

  const controls = document.createElement('div');
  controls.className = 'lth-journal-controls';

  const dateInput = document.createElement('input');
  dateInput.type = 'date';
  dateInput.className = 'lth-journal-date-input';

  const generateButton = document.createElement('button');
  generateButton.type = 'button';
  generateButton.className = 'lth-journal-primary-btn';

  const shortcutHint = document.createElement('p');
  shortcutHint.className = 'lth-journal-hint';

  const listEl = document.createElement('div');
  listEl.className = 'lth-journal-list';

  const mainEl = document.createElement('main');
  mainEl.className = 'lth-journal-main';

  controls.append(dateInput, generateButton, shortcutHint);
  sidebarHeader.append(brand, controls);
  sidebar.append(sidebarHeader, listEl);
  root.append(sidebar, mainEl);
  container.replaceChildren(root);

  let entries: readonly JournalEntryDto[] = [];
  let busy = false;
  let disposed = false;

  const storedDraft = context.storage.get<string>(DRAFT_DATE_STORAGE_KEY);
  let activeDate =
    parseRouteDate(context.navigation.path) ??
    (storedDraft && DATE_PATTERN.test(storedDraft) ? storedDraft : todayUtcDate());

  const applyTheme = () => {
    root.dataset.colorScheme = context.theme.get();
  };

  const renderList = (messages: Messages) => {
    listEl.replaceChildren();
    if (entries.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'lth-journal-list-empty';
      empty.textContent = messages.emptyList;
      listEl.append(empty);
      return;
    }

    for (const entry of entries) {
      const item = document.createElement('button');
      item.type = 'button';
      item.className = 'lth-journal-list-item';
      if (entry.date === activeDate) {
        item.setAttribute('aria-current', 'page');
      }

      const dateText = document.createElement('span');
      dateText.className = 'lth-journal-list-date';
      dateText.textContent = entry.date;

      const meta = document.createElement('span');
      meta.className = 'lth-journal-list-meta';
      meta.textContent = `${messages.activityCount(entry.activities.length)} · ${entry.usedLlm ? messages.badgeLlm : messages.badgeFallback}`;

      item.append(dateText, meta);
      item.addEventListener('click', () => {
        activeDate = entry.date;
        context.storage.set(DRAFT_DATE_STORAGE_KEY, entry.date);
        context.navigation.navigate(`/entries/${entry.date}`);
        render();
      });
      listEl.append(item);
    }
  };

  const renderDetail = (messages: Messages) => {
    mainEl.replaceChildren();
    const selected = entries.find((entry) => entry.date === activeDate) ?? null;
    if (!selected) {
      const empty = document.createElement('section');
      empty.className = 'lth-journal-empty';
      const title = document.createElement('h2');
      title.textContent = messages.emptyDetailTitle;
      const body = document.createElement('p');
      body.textContent = messages.emptyDetailBody;
      empty.append(title, body);
      mainEl.append(empty);
      return;
    }

    const article = document.createElement('article');
    article.className = 'lth-journal-article';

    const header = document.createElement('header');
    header.className = 'lth-journal-header';
    const title = document.createElement('h2');
    title.className = 'lth-journal-title';
    title.textContent = selected.title;

    const badges = document.createElement('div');
    badges.className = 'lth-journal-badges';
    const modeBadge = document.createElement('span');
    modeBadge.className = 'lth-journal-badge';
    modeBadge.dataset.llm = String(selected.usedLlm);
    modeBadge.textContent = selected.usedLlm ? messages.badgeLlm : messages.badgeFallback;

    const modelBadge = document.createElement('span');
    modelBadge.className = 'lth-journal-badge';
    modelBadge.textContent = selected.model;

    badges.append(modeBadge, modelBadge);
    header.append(title, badges);

    const summaryCard = document.createElement('section');
    summaryCard.className = 'lth-journal-card';
    const summaryHeading = document.createElement('h3');
    summaryHeading.className = 'lth-journal-section-title';
    summaryHeading.textContent = messages.summarySection;
    const summaryBody = document.createElement('p');
    summaryBody.className = 'lth-journal-summary';
    summaryBody.textContent = selected.summary;
    summaryCard.append(summaryHeading, summaryBody);

    const activitiesCard = document.createElement('section');
    activitiesCard.className = 'lth-journal-card';
    const activitiesHeading = document.createElement('h3');
    activitiesHeading.className = 'lth-journal-section-title';
    activitiesHeading.textContent = `${messages.activitiesSection} (${selected.activities.length})`;
    activitiesCard.append(activitiesHeading);

    if (selected.activities.length === 0) {
      const none = document.createElement('p');
      none.className = 'lth-journal-hint';
      none.textContent = messages.noActivities;
      activitiesCard.append(none);
    } else {
      const activitiesList = document.createElement('div');
      activitiesList.className = 'lth-journal-activities';
      for (const activity of selected.activities) {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'lth-journal-activity';

        const body = document.createElement('div');
        body.className = 'lth-journal-activity-body';

        const actTitle = document.createElement('span');
        actTitle.className = 'lth-journal-activity-title';
        actTitle.textContent = `[${formatSourceLabel(activity.source, messages)}] ${activity.title}`;

        body.append(actTitle);
        if (activity.detail) {
          const detail = document.createElement('span');
          detail.className = 'lth-journal-activity-detail';
          detail.textContent = activity.detail;
          body.append(detail);
        }

        const action = document.createElement('span');
        action.className = 'lth-journal-activity-action';
        action.textContent = messages.openInWorkspace;

        button.append(body, action);
        button.addEventListener('click', () => {
          context.openResource(activity.resourceUri);
        });
        activitiesList.append(button);
      }
      activitiesCard.append(activitiesList);
    }

    article.append(header, summaryCard, activitiesCard);
    mainEl.append(article);
  };

  const render = () => {
    if (disposed) return;
    const messages = resolveMessages(context.locale.get());
    applyTheme();
    brand.textContent = messages.heading;
    dateInput.value = activeDate;
    dateInput.ariaLabel = messages.heading;
    generateButton.disabled = busy;
    generateButton.textContent = busy ? messages.generating : messages.generate;
    shortcutHint.textContent = messages.shortcutHint;
    renderList(messages);
    renderDetail(messages);
  };

  const loadEntries = async () => {
    try {
      const response = await context.api.fetchJson<ListEntriesResponse>('entries');
      if (disposed) return;
      entries = response.entries;
      context.setPageBadge(entries.length > 0 ? entries.length : null);
      if (
        !parseRouteDate(context.navigation.path) &&
        entries.length > 0 &&
        !entries.some((e) => e.date === activeDate)
      ) {
        activeDate = entries[0].date;
      }
      render();
    } catch (error) {
      if (disposed || context.signal.aborted) return;
      const messages = resolveMessages(context.locale.get());
      context.notify({
        tone: 'negative',
        title: messages.failedTitle,
        description: describeError(error),
      });
    }
  };

  const triggerGenerate = async () => {
    if (busy || disposed) return;
    const targetDate = DATE_PATTERN.test(dateInput.value) ? dateInput.value : activeDate;
    activeDate = targetDate;
    context.storage.set(DRAFT_DATE_STORAGE_KEY, targetDate);
    busy = true;
    render();
    try {
      const generated = await context.api.fetchJson<JournalEntryDto>(
        `entries/${encodeURIComponent(targetDate)}:generate`,
        { method: 'POST' },
      );
      if (disposed) return;
      const remaining = entries.filter((item) => item.date !== generated.date);
      entries = [generated, ...remaining].sort((a, b) => b.date.localeCompare(a.date));
      activeDate = generated.date;
      context.setPageBadge(entries.length);
      context.navigation.navigate(`/entries/${generated.date}`);
      const messages = resolveMessages(context.locale.get());
      context.notify({
        tone: 'positive',
        title: messages.generatedTitle,
        description: generated.title,
      });
    } catch (error) {
      if (disposed || context.signal.aborted) return;
      const messages = resolveMessages(context.locale.get());
      context.notify({
        tone: 'negative',
        title: messages.failedTitle,
        description: describeError(error),
      });
    } finally {
      busy = false;
      render();
    }
  };

  const onDateChange = () => {
    if (DATE_PATTERN.test(dateInput.value)) {
      activeDate = dateInput.value;
      context.storage.set(DRAFT_DATE_STORAGE_KEY, activeDate);
      render();
    }
  };

  const onGenerateClick = () => {
    void triggerGenerate();
  };

  dateInput.addEventListener('change', onDateChange);
  generateButton.addEventListener('click', onGenerateClick);

  const cleanups: Array<() => void> = [
    context.theme.subscribe(render),
    context.locale.subscribe(render),
    context.navigation.subscribe(() => {
      const routeDate = parseRouteDate(context.navigation.path);
      if (routeDate) {
        activeDate = routeDate;
        render();
      }
    }),
    context.events.subscribe('journal.updated', () => {
      void loadEntries();
    }),
    context.shortcuts.register('Mod+Enter', (event) => {
      event.preventDefault();
      void triggerGenerate();
    }),
  ];

  render();
  void loadEntries();

  return {
    update: render,
    unmount() {
      disposed = true;
      dateInput.removeEventListener('change', onDateChange);
      generateButton.removeEventListener('click', onGenerateClick);
      for (const cleanup of cleanups) {
        cleanup();
      }
      container.replaceChildren();
    },
  };
}
