import type {
  AccessGrantMode,
  AccessManagementResponse,
  AuthClientMode,
  BootstrapResponse,
  CapabilitiesResponse,
  CapabilityAction,
  CapabilityGroup,
  CapabilityInvokeResponse,
  CapabilityParameter,
  CapabilityParameterKind,
  ClientAuthDescriptorInfo,
  DaoResponse,
  FsBrowseResponse,
  IssuedApiKeyResponse,
  IssuedGrantInfo,
  ManagedApiKeyInfo,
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
  SpaceInfo,
  WebPageSummary,
  WebResourceLinkSummary,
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
    space: raw.space ?? '',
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

function normalizeAuthDescriptor(
  raw: Partial<ClientAuthDescriptorInfo> | undefined,
  accessEnabled: boolean,
): ClientAuthDescriptorInfo {
  const mode: AuthClientMode =
    raw?.mode === 'form' || raw?.mode === 'redirect' || raw?.mode === 'none'
      ? raw.mode
      : accessEnabled
        ? 'form'
        : 'none';
  return {
    mode,
    providerId: raw?.providerId || (accessEnabled ? 'session' : 'local'),
    displayName: raw?.displayName ?? '',
    loginUri: raw?.loginUri ?? '',
  };
}

function normalizeSpaceInfo(raw: Partial<SpaceInfo> | undefined): SpaceInfo {
  return {
    spaceId: raw?.spaceId ?? '',
    displayName: raw?.displayName || raw?.spaceId || '',
    defaultSpace: Boolean(raw?.defaultSpace),
    canManage: Boolean(raw?.canManage),
    shared: Boolean(raw?.shared),
  };
}

function normalizeResourceLink(
  raw: Partial<WebResourceLinkSummary> | undefined,
): WebResourceLinkSummary {
  return {
    viewerPluginId: raw?.viewerPluginId ?? '',
    pluginKey: raw?.pluginKey ?? '',
    resourcePattern: raw?.resourcePattern ?? '',
    pageId: raw?.pageId ?? '',
    subPathTemplate: raw?.subPathTemplate ?? '',
  };
}

function normalizeManagedApiKey(raw: Partial<ManagedApiKeyInfo> | undefined): ManagedApiKeyInfo {
  return {
    keyId: raw?.keyId ?? '',
    displayName: raw?.displayName ?? '',
    principal: raw?.principal ?? '',
    maxMode: raw?.maxMode || 'read',
    scopedSpace: raw?.scopedSpace ?? '',
    expireTime: raw?.expireTime || null,
    createTime: raw?.createTime || null,
  };
}

export async function inspectWorkspaceStatus(): Promise<WebStatusResponse> {
  const response = await fetch('/api/v1/workspace:inspectWorkspaceStatus', { cache: 'no-store' });
  if (!response.ok) {
    throw new ApiError(response.status, `Unable to reach host status (${response.status}).`, null, {
      hasServerMessage: false,
    });
  }
  const raw = (await response.json()) as Partial<WebStatusResponse> | null;
  const accessEnabled = Boolean(raw?.accessEnabled);
  return {
    accessEnabled,
    clusterId: raw?.clusterId ?? '',
    authDescriptor: normalizeAuthDescriptor(raw?.authDescriptor, accessEnabled),
    permissionProviderId: raw?.permissionProviderId || (accessEnabled ? 'direct-grant' : 'local'),
  };
}

export async function bootstrapWorkspace(): Promise<BootstrapResponse> {
  interface RawBootstrap {
    accessEnabled?: boolean;
    session?: {
      username?: string;
      space?: string;
      expireTime?: string;
      managesSpace?: boolean;
      canManageOperations?: boolean;
      grants?: Partial<WorkspaceGrant>[];
      principalId?: string;
      displayName?: string;
      authProviderId?: string;
      maxMode?: string;
      canCreateSpaces?: boolean;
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
    accessibleSpaces?: Array<Partial<SpaceInfo>>;
    authDescriptor?: Partial<ClientAuthDescriptorInfo>;
    permissionProviderId?: string;
    resourceLinks?: Array<Partial<WebResourceLinkSummary>>;
  }

  const raw = await hostFetchJson<RawBootstrap>('/api/v1/workspace:bootstrap');
  const accessEnabled = Boolean(raw?.accessEnabled);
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
    accessEnabled,
    session: {
      username: raw?.session?.username ?? '',
      space: raw?.session?.space ?? '',
      expireTime: raw?.session?.expireTime || null,
      managesSpace: Boolean(raw?.session?.managesSpace),
      canManageOperations: Boolean(raw?.session?.canManageOperations),
      grants: (raw?.session?.grants ?? []).map((grant) => ({
        uri: grant.uri ?? '',
        canRead: Boolean(grant.canRead),
        canWrite: Boolean(grant.canWrite),
        canManage: Boolean(grant.canManage),
        denied: Boolean(grant.denied),
      })),
      principalId: raw?.session?.principalId ?? '',
      displayName: raw?.session?.displayName || raw?.session?.username || '',
      authProviderId: raw?.session?.authProviderId || (accessEnabled ? 'session' : 'local'),
      maxMode: raw?.session?.maxMode || 'all',
      canCreateSpaces: Boolean(raw?.session?.canCreateSpaces),
    },
    activePluginIds: normalizeStringArray(raw?.activePluginIds),
    pages,
    cluster: {
      id: raw?.cluster?.id ?? '',
      resources: normalizeStringArray(raw?.cluster?.resources),
      peerCount: Number(raw?.cluster?.peerCount ?? 0),
    },
    accessibleSpaces: (raw?.accessibleSpaces ?? []).map(normalizeSpaceInfo),
    authDescriptor: normalizeAuthDescriptor(raw?.authDescriptor, accessEnabled),
    permissionProviderId: raw?.permissionProviderId || (accessEnabled ? 'direct-grant' : 'local'),
    resourceLinks: (raw?.resourceLinks ?? []).map(normalizeResourceLink),
  };
}

export async function addWorkspaceSpace(
  displayName: string,
  spaceId?: string,
  shared = false,
): Promise<SpaceInfo> {
  const raw = await hostFetchJson<{ space?: Partial<SpaceInfo> }>(
    '/api/v1/workspace:addWorkspaceSpace',
    {
      method: 'POST',
      body: JSON.stringify({
        displayName,
        spaceId: spaceId?.trim() || undefined,
        shared,
      }),
    },
  );
  return normalizeSpaceInfo(raw?.space);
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
      resourceUri: hit.resourceUri ?? '',
    })),
  };
}

export async function inspectAccess(): Promise<AccessManagementResponse> {
  interface RawInspectAccess {
    accessEnabled?: boolean;
    canManageUsers?: boolean;
    canManageDevices?: boolean;
    canManageSpaceGrants?: boolean;
    ownedDevices?: string[];
    users?: Array<Partial<ManagedUserInfo>>;
    devices?: Array<Partial<ManagedDeviceInfo>>;
    issuedGrants?: Array<Partial<IssuedGrantInfo>>;
    permissionProviderId?: string;
    supportsDirectGrants?: boolean;
    supportsPasswordUsers?: boolean;
    supportsApiKeys?: boolean;
    spaces?: Array<Partial<SpaceInfo>>;
    apiKeys?: Array<Partial<ManagedApiKeyInfo>>;
  }

  const raw = await hostFetchJson<RawInspectAccess>('/api/v1/access:inspect');
  return {
    accessEnabled: Boolean(raw?.accessEnabled),
    canManageUsers: Boolean(raw?.canManageUsers),
    canManageDevices: Boolean(raw?.canManageDevices),
    canManageSpaceGrants: Boolean(raw?.canManageSpaceGrants),
    ownedDevices: normalizeStringArray(raw?.ownedDevices),
    users: (raw?.users ?? []).map((user) => ({
      userId: user.userId ?? '',
      username: user.username ?? '',
      defaultSpace: user.defaultSpace ?? '',
    })),
    devices: (raw?.devices ?? []).map((device) => ({
      device: device.device ?? '',
      ownerUsername: device.ownerUsername ?? '',
      ownerSpace: device.ownerSpace ?? '',
    })),
    issuedGrants: (raw?.issuedGrants ?? []).map((grant) => ({
      username: grant.username ?? '',
      uri: grant.uri ?? '',
      canRead: Boolean(grant.canRead),
      canWrite: Boolean(grant.canWrite),
      canManage: Boolean(grant.canManage),
      denied: Boolean(grant.denied),
      subjectKind: grant.subjectKind === 'group' ? 'group' : 'principal',
    })),
    permissionProviderId:
      raw?.permissionProviderId || (raw?.accessEnabled ? 'direct-grant' : 'local'),
    supportsDirectGrants: Boolean(raw?.supportsDirectGrants),
    supportsPasswordUsers: Boolean(raw?.supportsPasswordUsers),
    supportsApiKeys: Boolean(raw?.supportsApiKeys),
    spaces: (raw?.spaces ?? []).map(normalizeSpaceInfo),
    apiKeys: (raw?.apiKeys ?? []).map(normalizeManagedApiKey),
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
    defaultSpace: raw?.user?.defaultSpace ?? '',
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
    ownerSpace: raw?.device?.ownerSpace ?? '',
  };
}

export async function configureAccessGrant(
  username: string,
  uri: string,
  mode: AccessGrantMode,
  options?: { subjectKind?: 'principal' | 'group'; denied?: boolean },
): Promise<IssuedGrantInfo> {
  const raw = await hostFetchJson<Partial<IssuedGrantInfo>>('/api/v1/access:configureAccessGrant', {
    method: 'POST',
    body: JSON.stringify({
      username,
      uri,
      mode,
      subjectKind: options?.subjectKind ?? 'principal',
      denied: Boolean(options?.denied),
    }),
  });
  return {
    username: raw?.username ?? username,
    uri: raw?.uri ?? uri,
    canRead: Boolean(raw?.canRead),
    canWrite: Boolean(raw?.canWrite),
    canManage: Boolean(raw?.canManage),
    denied: Boolean(raw?.denied),
    subjectKind: raw?.subjectKind === 'group' ? 'group' : 'principal',
  };
}

export async function issueAccessApiKey(
  displayName: string,
  maxMode: Exclude<AccessGrantMode, 'none'>,
  scopedSpace?: string,
  expireTime?: string,
): Promise<IssuedApiKeyResponse> {
  const raw = await hostFetchJson<{ token?: string; apiKey?: Partial<ManagedApiKeyInfo> }>(
    '/api/v1/access:issueAccessApiKey',
    {
      method: 'POST',
      body: JSON.stringify({
        displayName,
        maxMode,
        scopedSpace: scopedSpace?.trim() || undefined,
        expireTime: expireTime?.trim() || undefined,
      }),
    },
  );
  return {
    token: raw?.token ?? '',
    apiKey: normalizeManagedApiKey(raw?.apiKey),
  };
}

export async function revokeAccessApiKey(keyId: string): Promise<void> {
  await hostFetchJson('/api/v1/access:revokeAccessApiKey', {
    method: 'POST',
    body: JSON.stringify({ keyId }),
  });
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
