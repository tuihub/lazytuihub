import type {
  AccessGrantMode,
  AccessManagementResponse,
  BootstrapResponse,
  CapabilitiesResponse,
  CapabilityAction,
  CapabilityGroup,
  CapabilityInvokeResponse,
  CapabilityParameter,
  CapabilityParameterKind,
  DaoResponse,
  FsBrowseResponse,
  IssuedGrantInfo,
  ManagedDeviceInfo,
  ManagedUserInfo,
  NodesResponse,
  PeerNodeStatus,
  PluginHookResponse,
  PluginSettingsResponse,
  PluginsResponse,
  PluginTaskView,
  PluginToggleResponse,
  PluginView,
  RetentionView,
  SchemaMigrationTrack,
  WebPageSummary,
  WebStatusResponse,
  WorkflowBoundaryInput,
  WorkflowBoundaryPort,
  WorkflowCatalogResponse,
  WorkflowConnection,
  WorkflowDataReference,
  WorkflowDefinition,
  WorkflowExecuteResponse,
  WorkflowExecutionTrace,
  WorkflowNodeDescriptor,
  WorkflowNodeProgress,
  WorkflowOutputItem,
  WorkflowOverview,
  WorkflowPlan,
  WorkflowPortDescriptor,
  WorkflowProblem,
  WorkspaceGrant,
  WorkspaceSearchHit,
  WorkspaceSearchResponse,
} from '../types/api';
import { ApiError, hostFetchJson } from './apiClient';

function parseJsonValue(raw: string | undefined): unknown {
  if (raw === undefined || raw.length === 0) {
    return undefined;
  }
  try {
    return JSON.parse(raw) as unknown;
  } catch {
    return raw;
  }
}

function normalizeStringArray(values: readonly string[] | undefined): string[] {
  return Array.isArray(values) ? [...values] : [];
}

function normalizeStringMap(values: Record<string, string> | undefined): Record<string, string> {
  return values && typeof values === 'object' ? { ...values } : {};
}

function normalizeCapabilityKind(raw: string | undefined): CapabilityParameterKind {
  switch (raw) {
    case 'number':
    case 'boolean':
    case 'enum':
    case 'secret':
      return raw;
    default:
      return 'text';
  }
}

function normalizePort(raw: Partial<WorkflowPortDescriptor> | undefined): WorkflowPortDescriptor {
  return {
    port: raw?.port ?? '',
    dataType: raw?.dataType ?? '',
    delivery: raw?.delivery ?? '',
  };
}

function normalizeConnection(raw: Partial<WorkflowConnection> | undefined): WorkflowConnection {
  return {
    source: raw?.source ?? '',
    sourcePort: raw?.sourcePort ?? '',
    target: raw?.target ?? '',
    targetPort: raw?.targetPort ?? '',
  };
}

function normalizeBoundaryPort(
  raw: Partial<WorkflowBoundaryPort> | undefined,
): WorkflowBoundaryPort {
  return {
    node: raw?.node ?? '',
    port: raw?.port ?? '',
  };
}

function normalizeDataReference(
  raw: Partial<WorkflowDataReference> | undefined,
): WorkflowDataReference | null {
  if (!raw) {
    return null;
  }
  return {
    type: raw.type ?? '',
    key: raw.key ?? '',
    account: raw.account ?? '',
  };
}

interface RawWorkflowNode {
  id?: string;
  type?: string;
  pluginId?: string;
  requiredResources?: string[];
  settingsJson?: string;
}

interface RawWorkflowDefinition {
  workflow?: string;
  nodes?: RawWorkflowNode[];
  connections?: Partial<WorkflowConnection>[];
  bufferCapacity?: number;
  inputs?: Partial<WorkflowBoundaryPort>[];
  outputs?: Partial<WorkflowBoundaryPort>[];
}

interface RawWorkflowPlan {
  bufferCapacity?: number;
  nodes?: Array<{
    id?: string;
    type?: string;
    pluginId?: string;
    instance?: string;
    candidates?: string[];
    executionMode?: string;
    requirements?: string[];
  }>;
  connections?: Partial<WorkflowConnection>[];
  unavailablePeers?: Record<string, string>;
  inputs?: Partial<WorkflowBoundaryPort>[];
  outputs?: Partial<WorkflowBoundaryPort>[];
}

interface RawWorkflowOverview {
  workflow?: string;
  definition?: RawWorkflowDefinition;
  executable?: boolean;
  problems?: Partial<WorkflowProblem>[];
  plan?: RawWorkflowPlan;
}

function normalizeWorkflowDefinition(
  raw: RawWorkflowDefinition | undefined,
  fallbackWorkflow: string,
): WorkflowDefinition {
  return {
    workflow: raw?.workflow || fallbackWorkflow,
    nodes: (raw?.nodes ?? []).map((node) => ({
      id: node.id ?? '',
      type: node.type ?? '',
      pluginId: node.pluginId || null,
      requiredResources: normalizeStringArray(node.requiredResources),
      settingsJson: node.settingsJson || '{}',
    })),
    connections: (raw?.connections ?? []).map(normalizeConnection),
    bufferCapacity: Number(raw?.bufferCapacity ?? 0),
    inputs: (raw?.inputs ?? []).map(normalizeBoundaryPort),
    outputs: (raw?.outputs ?? []).map(normalizeBoundaryPort),
  };
}

function normalizeWorkflowPlan(raw: RawWorkflowPlan | undefined): WorkflowPlan | null {
  if (!raw) {
    return null;
  }
  return {
    bufferCapacity: Number(raw.bufferCapacity ?? 0),
    nodes: (raw.nodes ?? []).map((node) => ({
      id: node.id ?? '',
      type: node.type ?? '',
      pluginId: node.pluginId || null,
      instance: node.instance ?? '',
      candidates: normalizeStringArray(node.candidates),
      executionMode: node.executionMode ?? '',
      requirements: normalizeStringArray(node.requirements),
    })),
    connections: (raw.connections ?? []).map(normalizeConnection),
    unavailablePeers: normalizeStringMap(raw.unavailablePeers),
    inputs: (raw.inputs ?? []).map(normalizeBoundaryPort),
    outputs: (raw.outputs ?? []).map(normalizeBoundaryPort),
  };
}

function normalizeWorkflowOverview(raw: RawWorkflowOverview | undefined): WorkflowOverview {
  const workflowName = raw?.workflow ?? raw?.definition?.workflow ?? '';
  return {
    workflow: workflowName,
    definition: normalizeWorkflowDefinition(raw?.definition, workflowName),
    executable: Boolean(raw?.executable),
    problems: (raw?.problems ?? []).map((problem) => ({
      nodeId: problem.nodeId || null,
      nodeType: problem.nodeType || null,
      pluginId: problem.pluginId || null,
      reason: problem.reason ?? '',
    })),
    plan: normalizeWorkflowPlan(raw?.plan),
  };
}

interface RawRetentionTargetView {
  saved?: {
    owner?: string;
    collection?: string;
    enabled?: boolean;
    lastCleanTime?: string;
    lastDeletedCount?: number;
    lastError?: string;
  };
  state?: string;
  reason?: string;
}

function normalizeRetentionView(raw: RawRetentionTargetView | undefined): RetentionView {
  const saved = raw?.saved;
  return {
    saved: {
      owner: saved?.owner ?? '',
      collection: saved?.collection ?? '',
      enabled: Boolean(saved?.enabled),
      lastCleanTime: saved?.lastCleanTime || null,
      lastDeletedCount: Number(saved?.lastDeletedCount ?? 0),
      lastError: saved?.lastError || null,
    },
    state: raw?.state ?? '',
    reason: raw?.reason || null,
  };
}

export function resolvePageTitle(
  page: Pick<WebPageSummary, 'title' | 'localizedTitles'>,
  locale: string,
): string {
  const exact = page.localizedTitles[locale]?.trim();
  if (exact) {
    return exact;
  }
  const targetLower = locale.toLowerCase();
  const targetLang = targetLower.split('-')[0];
  let prefixMatch: string | null = null;
  for (const [key, value] of Object.entries(page.localizedTitles)) {
    const trimmed = value.trim();
    if (!trimmed) {
      continue;
    }
    const keyLower = key.toLowerCase();
    if (keyLower === targetLower) {
      return trimmed;
    }
    if (!prefixMatch && keyLower.split('-')[0] === targetLang) {
      prefixMatch = trimmed;
    }
  }
  return prefixMatch ?? page.title;
}

export async function inspectWorkspaceStatus(): Promise<WebStatusResponse> {
  const response = await fetch('/api/v1/workspace:inspectWorkspaceStatus', { cache: 'no-store' });
  if (!response.ok) {
    throw new ApiError(response.status, `Unable to reach host status (${response.status}).`, null, {
      hasServerMessage: false,
    });
  }
  const raw = (await response.json()) as Partial<WebStatusResponse> | null;
  return {
    accessEnabled: Boolean(raw?.accessEnabled),
    clusterId: raw?.clusterId ?? '',
  };
}

export async function bootstrapWorkspace(): Promise<BootstrapResponse> {
  interface RawBootstrap {
    accessEnabled?: boolean;
    session?: {
      username?: string;
      account?: string;
      expireTime?: string;
      ownsAccount?: boolean;
      canManageOperations?: boolean;
      grants?: Partial<WorkspaceGrant>[];
    };
    activePluginIds?: string[];
    pages?: Array<{
      pluginId?: string;
      id?: string;
      title?: string;
      localizedTitles?: Record<string, string>;
      icon?: string;
      order?: number;
      entryUri?: string;
      styleUri?: string;
    }>;
    cluster?: {
      id?: string;
      resources?: string[];
      peerCount?: number;
    };
  }

  const raw = await hostFetchJson<RawBootstrap>('/api/v1/workspace:bootstrap');
  const pages: WebPageSummary[] = (raw?.pages ?? []).map((page) => ({
    pluginId: page.pluginId ?? '',
    id: page.id ?? '',
    title: page.title ?? '',
    localizedTitles: normalizeStringMap(page.localizedTitles),
    icon: page.icon || null,
    order: Number(page.order ?? 0),
    entryUri: page.entryUri || null,
    styleUri: page.styleUri || null,
  }));

  return {
    accessEnabled: Boolean(raw?.accessEnabled),
    session: {
      username: raw?.session?.username ?? '',
      account: raw?.session?.account ?? '',
      expireTime: raw?.session?.expireTime || null,
      ownsAccount: Boolean(raw?.session?.ownsAccount),
      canManageOperations: Boolean(raw?.session?.canManageOperations),
      grants: (raw?.session?.grants ?? []).map((grant) => ({
        uri: grant.uri ?? '',
        canRead: Boolean(grant.canRead),
        canWrite: Boolean(grant.canWrite),
      })),
    },
    activePluginIds: normalizeStringArray(raw?.activePluginIds),
    pages,
    cluster: {
      id: raw?.cluster?.id ?? '',
      resources: normalizeStringArray(raw?.cluster?.resources),
      peerCount: Number(raw?.cluster?.peerCount ?? 0),
    },
  };
}

export async function inspectCluster(): Promise<NodesResponse> {
  interface RawCluster {
    primary?: {
      id?: string;
      resources?: string[];
      repeatableOperations?: string[];
      ownedOperations?: string[];
      exportedOperations?: string[];
    };
    peers?: Array<{
      endpoint?: string;
      id?: string;
      online?: boolean;
      resources?: string[];
      repeatableOperations?: string[];
      ownedOperations?: string[];
      exportedOperations?: string[];
      error?: string;
    }>;
  }

  const raw = await hostFetchJson<RawCluster>('/api/v1/cluster:inspect');
  const peers: PeerNodeStatus[] = (raw?.peers ?? []).map((peer) => ({
    endpoint: peer.endpoint ?? '',
    id: peer.id || null,
    online: Boolean(peer.online),
    resources: normalizeStringArray(peer.resources),
    repeatableOperations: normalizeStringArray(peer.repeatableOperations),
    ownedOperations: normalizeStringArray(peer.ownedOperations),
    exportedOperations: normalizeStringArray(peer.exportedOperations),
    error: peer.error || null,
  }));

  return {
    primary: {
      id: raw?.primary?.id ?? '',
      resources: normalizeStringArray(raw?.primary?.resources),
      repeatableOperations: normalizeStringArray(raw?.primary?.repeatableOperations),
      ownedOperations: normalizeStringArray(raw?.primary?.ownedOperations),
      exportedOperations: normalizeStringArray(raw?.primary?.exportedOperations),
    },
    peers,
  };
}

export async function inspectWorkflowCatalog(): Promise<WorkflowCatalogResponse> {
  interface RawCatalog {
    nodes?: Array<{
      type?: string;
      module?: string;
      ownerPlugin?: string;
      requiredResource?: string;
      inputs?: Partial<WorkflowPortDescriptor>[];
      outputs?: Partial<WorkflowPortDescriptor>[];
    }>;
    workflows?: RawWorkflowOverview[];
  }

  const raw = await hostFetchJson<RawCatalog>('/api/v1/workflows:inspectWorkflowCatalog');
  const nodes: WorkflowNodeDescriptor[] = (raw?.nodes ?? []).map((descriptor) => ({
    type: descriptor.type ?? '',
    module: descriptor.module ?? '',
    ownerPlugin: descriptor.ownerPlugin || null,
    requiredResource: descriptor.requiredResource || null,
    inputs: (descriptor.inputs ?? []).map(normalizePort),
    outputs: (descriptor.outputs ?? []).map(normalizePort),
  }));

  return {
    nodes,
    workflows: (raw?.workflows ?? []).map(normalizeWorkflowOverview),
  };
}

interface RawWorkflowOutput {
  reference?: Partial<WorkflowDataReference>;
  payloadJson?: string;
}

interface RawWorkflowNodeProgress {
  nodeId?: string;
  state?: string;
  messageKey?: string;
  missingPorts?: string[];
  instance?: string;
  reference?: Partial<WorkflowDataReference>;
  detail?: string;
}

interface RawWorkflowExecutionTrace {
  workflow?: string;
  overview?: RawWorkflowOverview;
  outputs?: RawWorkflowOutput[];
  progress?: RawWorkflowNodeProgress[];
}

function normalizeWorkflowOutputs(
  rawOutputs: readonly RawWorkflowOutput[] | undefined,
): WorkflowOutputItem[] {
  return (rawOutputs ?? []).map((output) => {
    const payloadJson = output.payloadJson ?? '';
    return {
      reference: normalizeDataReference(output.reference),
      payloadJson,
      payload: parseJsonValue(payloadJson),
    };
  });
}

function normalizeWorkflowProgress(
  rawProgress: readonly RawWorkflowNodeProgress[] | undefined,
): WorkflowNodeProgress[] {
  return (rawProgress ?? []).map((item) => ({
    nodeId: item.nodeId ?? '',
    state: item.state ?? '',
    messageKey: item.messageKey || null,
    missingPorts: normalizeStringArray(item.missingPorts),
    instance: item.instance || null,
    reference: normalizeDataReference(item.reference),
    detail: item.detail || null,
  }));
}

function normalizeWorkflowExecutionTrace(raw: RawWorkflowExecutionTrace): WorkflowExecutionTrace {
  const overview = normalizeWorkflowOverview(raw.overview);
  return {
    workflow: raw.workflow || overview.workflow,
    overview,
    outputs: normalizeWorkflowOutputs(raw.outputs),
    progress: normalizeWorkflowProgress(raw.progress),
  };
}

export async function executeWorkflow(
  workflowName: string,
  boundaryInputs?: readonly WorkflowBoundaryInput[],
): Promise<WorkflowExecuteResponse> {
  interface RawExecute {
    workflow?: string;
    outputs?: RawWorkflowOutput[];
    progress?: RawWorkflowNodeProgress[];
  }

  const body =
    boundaryInputs && boundaryInputs.length > 0 ? JSON.stringify({ boundaryInputs }) : '{}';

  const raw = await hostFetchJson<RawExecute>(
    `/api/v1/workflows/${encodeURIComponent(workflowName)}:executeWorkflow`,
    {
      method: 'POST',
      body,
    },
  );

  return {
    workflow: raw?.workflow || workflowName,
    outputs: normalizeWorkflowOutputs(raw?.outputs),
    progress: normalizeWorkflowProgress(raw?.progress),
  };
}

export async function inspectCapabilities(): Promise<CapabilitiesResponse> {
  interface RawCapabilities {
    groups?: Array<{
      group?: string;
      actions?: Array<{
        action?: string;
        description?: string;
        dataLossNotice?: string;
        parameters?: Array<{
          parameter?: string;
          kind?: string;
          optional?: boolean;
          defaultValueJson?: string;
          choices?: string[];
          valueType?: string;
        }>;
      }>;
    }>;
  }

  const raw = await hostFetchJson<RawCapabilities>('/api/v1/capabilities:inspect');
  const groups: CapabilityGroup[] = (raw?.groups ?? []).map((group) => ({
    group: group.group ?? '',
    actions: (group.actions ?? []).map<CapabilityAction>((action) => ({
      action: action.action ?? '',
      description: action.description ?? '',
      dataLossNotice: action.dataLossNotice || null,
      parameters: (action.parameters ?? []).map<CapabilityParameter>((param) => ({
        parameter: param.parameter ?? '',
        kind: normalizeCapabilityKind(param.kind),
        optional: Boolean(param.optional),
        defaultValueJson: param.defaultValueJson || null,
        defaultValue: parseJsonValue(param.defaultValueJson),
        choices: normalizeStringArray(param.choices),
        valueType: param.valueType ?? '',
      })),
    })),
  }));

  return { groups };
}

export async function invokeCapability(
  request: {
    group: string;
    action: string;
    argumentsJson: Record<string, string>;
    secrets: Record<string, string>;
  },
  signal?: AbortSignal,
): Promise<CapabilityInvokeResponse> {
  interface RawInvoke {
    ok?: boolean;
    resultJson?: string;
    outputsJson?: string[];
    notifications?: string[];
    workflowTraces?: RawWorkflowExecutionTrace[];
  }

  const raw = await hostFetchJson<RawInvoke>('/api/v1/capabilities:invokeCapability', {
    method: 'POST',
    body: JSON.stringify(request),
    signal,
  });

  const outputsJson = normalizeStringArray(raw?.outputsJson);
  return {
    ok: Boolean(raw?.ok),
    resultJson: raw?.resultJson || null,
    result: parseJsonValue(raw?.resultJson),
    outputsJson,
    outputs: outputsJson.map((item) => parseJsonValue(item)),
    notifications: normalizeStringArray(raw?.notifications),
    workflowTraces: (raw?.workflowTraces ?? []).map(normalizeWorkflowExecutionTrace),
  };
}

export async function queryWorkspace(
  query: string,
  limitPerPlugin = 8,
  signal?: AbortSignal,
): Promise<WorkspaceSearchResponse> {
  interface RawQueryWorkspace {
    hits?: Array<Partial<WorkspaceSearchHit>>;
  }

  const params = new URLSearchParams();
  params.set('query', query);
  if (limitPerPlugin > 0) {
    params.set('limit_per_plugin', String(limitPerPlugin));
  }
  const raw = await hostFetchJson<RawQueryWorkspace>(`/api/v1/workspace:query?${params}`, {
    signal,
  });
  return {
    hits: (raw?.hits ?? []).map((hit) => ({
      pluginId: hit.pluginId ?? '',
      category: hit.category ?? '',
      title: hit.title ?? '',
      subtitle: hit.subtitle ?? '',
      targetPath: hit.targetPath ?? '',
    })),
  };
}

export async function inspectAccess(): Promise<AccessManagementResponse> {
  interface RawInspectAccess {
    accessEnabled?: boolean;
    canManageUsers?: boolean;
    canManageDevices?: boolean;
    canManageAccountGrants?: boolean;
    ownedDevices?: string[];
    users?: Array<Partial<ManagedUserInfo>>;
    devices?: Array<Partial<ManagedDeviceInfo>>;
    issuedGrants?: Array<Partial<IssuedGrantInfo>>;
  }

  const raw = await hostFetchJson<RawInspectAccess>('/api/v1/access:inspect');
  return {
    accessEnabled: Boolean(raw?.accessEnabled),
    canManageUsers: Boolean(raw?.canManageUsers),
    canManageDevices: Boolean(raw?.canManageDevices),
    canManageAccountGrants: Boolean(raw?.canManageAccountGrants),
    ownedDevices: normalizeStringArray(raw?.ownedDevices),
    users: (raw?.users ?? []).map((user) => ({
      userId: user.userId ?? '',
      username: user.username ?? '',
      account: user.account ?? '',
    })),
    devices: (raw?.devices ?? []).map((device) => ({
      device: device.device ?? '',
      ownerUsername: device.ownerUsername ?? '',
      ownerAccount: device.ownerAccount ?? '',
    })),
    issuedGrants: (raw?.issuedGrants ?? []).map((grant) => ({
      username: grant.username ?? '',
      uri: grant.uri ?? '',
      canRead: Boolean(grant.canRead),
      canWrite: Boolean(grant.canWrite),
    })),
  };
}

export async function addAccessUser(username: string, password: string): Promise<ManagedUserInfo> {
  const raw = await hostFetchJson<{ user?: Partial<ManagedUserInfo> }>(
    '/api/v1/access:addAccessUser',
    {
      method: 'POST',
      body: JSON.stringify({ username, password }),
    },
  );
  return {
    userId: raw?.user?.userId ?? '',
    username: raw?.user?.username ?? username,
    account: raw?.user?.account ?? '',
  };
}

export async function assignDeviceOwner(
  device: string,
  username: string,
): Promise<ManagedDeviceInfo> {
  const raw = await hostFetchJson<{ device?: Partial<ManagedDeviceInfo> }>(
    '/api/v1/access:assignDeviceOwner',
    {
      method: 'POST',
      body: JSON.stringify({ device, username }),
    },
  );
  return {
    device: raw?.device?.device ?? device,
    ownerUsername: raw?.device?.ownerUsername ?? username,
    ownerAccount: raw?.device?.ownerAccount ?? '',
  };
}

export async function configureAccessGrant(
  username: string,
  uri: string,
  mode: AccessGrantMode,
): Promise<IssuedGrantInfo> {
  const raw = await hostFetchJson<Partial<IssuedGrantInfo>>('/api/v1/access:configureAccessGrant', {
    method: 'POST',
    body: JSON.stringify({ username, uri, mode }),
  });
  return {
    username: raw?.username ?? username,
    uri: raw?.uri ?? uri,
    canRead: Boolean(raw?.canRead),
    canWrite: Boolean(raw?.canWrite),
  };
}

export async function browseFilesystem(path?: string): Promise<FsBrowseResponse> {
  interface RawBrowse {
    path?: string;
    parent?: string;
    home?: string;
    entries?: Array<{ displayName?: string; path?: string }>;
  }

  const qs = path ? `?path=${encodeURIComponent(path)}` : '';
  const raw = await hostFetchJson<RawBrowse>(`/api/v1/filesystem:browse${qs}`);
  return {
    path: raw?.path || null,
    parent: raw?.parent || null,
    home: raw?.home || null,
    entries: (raw?.entries ?? []).map((entry) => ({
      displayName: entry.displayName ?? '',
      path: entry.path ?? '',
    })),
  };
}

export async function inspectPluginCatalog(): Promise<PluginsResponse> {
  interface RawPluginCatalog {
    discoveryError?: string;
    plugins?: Array<{
      saved?: {
        spec?: {
          id?: string;
          displayName?: string;
          assembly?: string;
          required?: boolean;
          version?: string;
          webEntry?: string;
        };
        enabled?: boolean;
        settingsJson?: string;
        declaration?: {
          nodes?: unknown[];
          dataTypes?: string[];
          commands?: string[];
          tasks?: unknown[];
          hasCleanup?: boolean;
          hasUninstall?: boolean;
          pages?: unknown[];
        };
      };
      availability?: string;
      activation?: string;
      reason?: string;
    }>;
    tasks?: Array<{
      pluginId?: string;
      taskId?: string;
      state?: string;
      detail?: string;
      workflows?: string[];
    }>;
  }

  const raw = await hostFetchJson<RawPluginCatalog>('/api/v1/plugins:inspectPluginCatalog');
  const plugins: PluginView[] = (raw?.plugins ?? []).map((plugin) => {
    const saved = plugin.saved;
    const spec = saved?.spec;
    const decl = saved?.declaration;
    return {
      saved: {
        spec: {
          id: spec?.id ?? '',
          displayName: spec?.displayName || spec?.id || '',
          assembly: spec?.assembly ?? '',
          required: Boolean(spec?.required),
          version: spec?.version || null,
          webEntry: spec?.webEntry || null,
        },
        enabled: Boolean(saved?.enabled),
        settingsJson: saved?.settingsJson || '{}',
        declaration: {
          nodes: Array.isArray(decl?.nodes) ? decl.nodes : [],
          dataTypes: normalizeStringArray(decl?.dataTypes),
          commands: normalizeStringArray(decl?.commands),
          tasks: Array.isArray(decl?.tasks) ? decl.tasks : [],
          hasCleanup: Boolean(decl?.hasCleanup),
          hasUninstall: Boolean(decl?.hasUninstall),
          pages: Array.isArray(decl?.pages) ? decl.pages : [],
        },
      },
      availability: plugin.availability ?? '',
      activation: plugin.activation ?? '',
      reason: plugin.reason || null,
    };
  });

  const tasks: PluginTaskView[] = (raw?.tasks ?? []).map((task) => ({
    pluginId: task.pluginId ?? '',
    taskId: task.taskId ?? '',
    state: task.state ?? '',
    detail: task.detail || null,
    workflows: normalizeStringArray(task.workflows),
  }));

  return {
    discoveryError: raw?.discoveryError || null,
    plugins,
    tasks,
  };
}

export async function setPluginEnabled(
  pluginId: string,
  enabled: boolean,
): Promise<PluginToggleResponse> {
  const verb = enabled ? 'enablePlugin' : 'disablePlugin';
  const raw = await hostFetchJson<Partial<PluginToggleResponse>>(
    `/api/v1/plugins/${encodeURIComponent(pluginId)}:${verb}`,
    {
      method: 'POST',
      body: '{}',
    },
  );
  return {
    pluginId: raw?.pluginId || pluginId,
    enabled: Boolean(raw?.enabled),
    restartRequired: Boolean(raw?.restartRequired),
  };
}

export async function configurePluginSettings(
  pluginId: string,
  settingsJson: string,
): Promise<PluginSettingsResponse> {
  const raw = await hostFetchJson<Partial<PluginSettingsResponse>>(
    `/api/v1/plugins/${encodeURIComponent(pluginId)}:configurePluginSettings`,
    {
      method: 'POST',
      body: JSON.stringify({ settingsJson }),
    },
  );
  return {
    pluginId: raw?.pluginId || pluginId,
    restartRequired: Boolean(raw?.restartRequired),
  };
}

export async function invokePluginHook(
  pluginId: string,
  hook: 'cleanup' | 'uninstall',
): Promise<PluginHookResponse> {
  const raw = await hostFetchJson<Partial<PluginHookResponse>>(
    `/api/v1/plugins/${encodeURIComponent(pluginId)}:invokePluginHook`,
    {
      method: 'POST',
      body: JSON.stringify({ hook }),
    },
  );
  return {
    pluginId: raw?.pluginId || pluginId,
    hook: raw?.hook || hook,
    completed: Boolean(raw?.completed),
  };
}

export async function inspectDao(): Promise<DaoResponse> {
  interface RawDao {
    cleanupNotice?: string;
    migrations?: Array<{
      ownerId?: string;
      appliedCount?: number;
      latestMigrationId?: string;
      lastApplyTime?: string;
    }>;
    retention?: RawRetentionTargetView[];
  }

  const raw = await hostFetchJson<RawDao>('/api/v1/dao:inspect');
  const migrations: SchemaMigrationTrack[] = (raw?.migrations ?? []).map((track) => ({
    ownerId: track.ownerId ?? '',
    appliedCount: Number(track.appliedCount ?? 0),
    latestMigrationId: track.latestMigrationId ?? '',
    lastApplyTime: track.lastApplyTime || null,
  }));

  return {
    cleanupNotice: raw?.cleanupNotice ?? '',
    migrations,
    retention: (raw?.retention ?? []).map(normalizeRetentionView),
  };
}

export async function cleanDaoRetention(): Promise<RetentionView[]> {
  const raw = await hostFetchJson<{ retention?: RawRetentionTargetView[] }>(
    '/api/v1/dao:cleanDaoRetention',
    {
      method: 'POST',
      body: '{}',
    },
  );
  return (raw?.retention ?? []).map(normalizeRetentionView);
}

export async function pauseDaoRetention(
  owner: string,
  collection: string,
): Promise<RetentionView[]> {
  const raw = await hostFetchJson<{ retention?: RawRetentionTargetView[] }>(
    '/api/v1/dao:pauseDaoRetention',
    {
      method: 'POST',
      body: JSON.stringify({ owner, collection }),
    },
  );
  return (raw?.retention ?? []).map(normalizeRetentionView);
}

export async function resumeDaoRetention(
  owner: string,
  collection: string,
): Promise<RetentionView[]> {
  const raw = await hostFetchJson<{ retention?: RawRetentionTargetView[] }>(
    '/api/v1/dao:resumeDaoRetention',
    {
      method: 'POST',
      body: JSON.stringify({ owner, collection }),
    },
  );
  return (raw?.retention ?? []).map(normalizeRetentionView);
}
