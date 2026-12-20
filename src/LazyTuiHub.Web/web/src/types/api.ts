export type AuthClientMode = 'none' | 'form' | 'redirect';

export interface ClientAuthDescriptorInfo {
  mode: AuthClientMode;
  providerId: string;
  displayName: string;
  loginUri: string;
}

export interface SpaceInfo {
  spaceId: string;
  displayName: string;
  defaultSpace: boolean;
  canManage: boolean;
  shared: boolean;
}

export interface WebResourceLinkSummary {
  viewerPluginId: string;
  scope: 'space' | 'global';
  pathPattern: string;
  pageId: string;
  subPathTemplate: string;
}

export interface WebStatusResponse {
  accessEnabled: boolean;
  clusterId: string;
  authDescriptor: ClientAuthDescriptorInfo;
  permissionProviderId: string;
}

export interface WorkspaceGrant {
  uri: string;
  canRead: boolean;
  canWrite: boolean;
  canManage: boolean;
  denied: boolean;
}

export interface SessionSummary {
  username: string;
  space: string;
  expireTime: string | null;
  managesSpace: boolean;
  canManageOperations: boolean;
  grants: WorkspaceGrant[];
  principalId: string;
  displayName: string;
  authProviderId: string;
  maxMode: string;
  canCreateSpaces: boolean;
}

export interface WebPageSummary {
  pluginId: string;
  id: string;
  title: string;
  localizedTitles: Record<string, string>;
  icon: string | null;
  order: number;
  entryUri: string | null;
  styleUri: string | null;
}

export interface ClusterSummary {
  id: string;
  resources: string[];
  peerCount: number;
}

export interface BootstrapResponse {
  accessEnabled: boolean;
  session: SessionSummary;
  activePluginIds: string[];
  pages: WebPageSummary[];
  cluster: ClusterSummary;
  accessibleSpaces: SpaceInfo[];
  authDescriptor: ClientAuthDescriptorInfo;
  permissionProviderId: string;
  resourceLinks: WebResourceLinkSummary[];
}

export interface AuthenticateUserResponse {
  token: string;
  space: string;
  expireTime: string | null;
}

export interface PrimaryNodeInfo {
  id: string;
  resources: string[];
  repeatableOperations: string[];
  ownedOperations: string[];
  exportedOperations: string[];
}

export interface PeerNodeStatus {
  endpoint: string;
  id: string | null;
  online: boolean;
  resources: string[];
  repeatableOperations: string[];
  ownedOperations: string[];
  exportedOperations: string[];
  error: string | null;
}

export interface NodesResponse {
  primary: PrimaryNodeInfo;
  peers: PeerNodeStatus[];
}

export interface WorkflowPortDescriptor {
  port: string;
  dataType: string;
  delivery: string;
}

export interface WorkflowNodeDescriptor {
  type: string;
  module: string;
  ownerPlugin: string | null;
  requiredResource: string | null;
  inputs: WorkflowPortDescriptor[];
  outputs: WorkflowPortDescriptor[];
}

export interface WorkflowNode {
  id: string;
  type: string;
  pluginId: string | null;
  requiredResources: string[];
  settingsJson: string;
}

export interface WorkflowConnection {
  source: string;
  sourcePort: string;
  target: string;
  targetPort: string;
}

export interface WorkflowBoundaryPort {
  node: string;
  port: string;
}

export interface WorkflowBoundaryInput {
  node: string;
  port: string;
  payloadsJson: string[];
}

export interface WorkflowDefinition {
  workflow: string;
  nodes: WorkflowNode[];
  connections: WorkflowConnection[];
  bufferCapacity: number;
  inputs: WorkflowBoundaryPort[];
  outputs: WorkflowBoundaryPort[];
}

export interface WorkflowProblem {
  nodeId: string | null;
  nodeType: string | null;
  pluginId: string | null;
  reason: string;
}

export interface WorkflowPlannedNode {
  id: string;
  type: string;
  pluginId: string | null;
  instance: string;
  candidates: string[];
  executionMode: string;
  requirements: string[];
}

export interface WorkflowPlan {
  bufferCapacity: number;
  nodes: WorkflowPlannedNode[];
  connections: WorkflowConnection[];
  unavailablePeers: Record<string, string>;
  inputs: WorkflowBoundaryPort[];
  outputs: WorkflowBoundaryPort[];
}

export interface WorkflowOverview {
  workflow: string;
  definition: WorkflowDefinition;
  executable: boolean;
  problems: WorkflowProblem[];
  plan: WorkflowPlan | null;
}

export interface WorkflowCatalogResponse {
  nodes: WorkflowNodeDescriptor[];
  workflows: WorkflowOverview[];
}

export interface WorkflowDataReference {
  type: string;
  key: string;
  space: string;
}

export interface WorkflowOutputItem {
  reference: WorkflowDataReference | null;
  payloadJson: string;
  payload: unknown;
}

export interface WorkflowNodeProgress {
  nodeId: string;
  state: string;
  messageKey: string | null;
  missingPorts: string[];
  instance: string | null;
  reference: WorkflowDataReference | null;
  detail: string | null;
}

export interface WorkflowExecuteResponse {
  workflow: string;
  outputs: WorkflowOutputItem[];
  progress: WorkflowNodeProgress[];
}

export interface WorkflowExecutionTrace {
  workflow: string;
  overview: WorkflowOverview;
  outputs: WorkflowOutputItem[];
  progress: WorkflowNodeProgress[];
}

export type CapabilityParameterKind = 'text' | 'number' | 'boolean' | 'enum' | 'secret';

export interface CapabilityParameter {
  parameter: string;
  kind: CapabilityParameterKind;
  optional: boolean;
  defaultValueJson: string | null;
  defaultValue: unknown;
  choices: string[];
  valueType: string;
}

export interface CapabilityAction {
  action: string;
  description: string;
  dataLossNotice: string | null;
  parameters: CapabilityParameter[];
}

export interface CapabilityGroup {
  group: string;
  actions: CapabilityAction[];
}

export interface CapabilitiesResponse {
  groups: CapabilityGroup[];
}

export interface CapabilityInvokeResponse {
  ok: boolean;
  resultJson: string | null;
  result: unknown;
  outputsJson: string[];
  outputs: unknown[];
  notifications: string[];
  workflowTraces: WorkflowExecutionTrace[];
}

export interface WorkspaceSearchHit {
  pluginId: string;
  category: string;
  title: string;
  subtitle: string;
  targetPath: string;
  resourceUri: string;
}

export interface WorkspaceSearchResponse {
  hits: WorkspaceSearchHit[];
}

export interface ManagedUserInfo {
  userId: string;
  username: string;
  defaultSpace: string;
}

export interface ManagedDeviceInfo {
  device: string;
  ownerUsername: string;
  ownerSpace: string;
}

export interface IssuedGrantInfo {
  username: string;
  uri: string;
  canRead: boolean;
  canWrite: boolean;
  canManage: boolean;
  denied: boolean;
  subjectKind: 'principal' | 'group';
}

export interface ManagedApiKeyInfo {
  keyId: string;
  displayName: string;
  principal: string;
  maxMode: string;
  scopedSpace: string;
  expireTime: string | null;
  createTime: string | null;
}

export interface IssuedApiKeyResponse {
  token: string;
  apiKey: ManagedApiKeyInfo;
}

export type AccessGrantMode = 'read' | 'write' | 'read-write' | 'manage' | 'all' | 'none';

export interface AccessManagementResponse {
  accessEnabled: boolean;
  canManageUsers: boolean;
  canManageDevices: boolean;
  canManageSpaceGrants: boolean;
  ownedDevices: string[];
  users: ManagedUserInfo[];
  devices: ManagedDeviceInfo[];
  issuedGrants: IssuedGrantInfo[];
  permissionProviderId: string;
  supportsDirectGrants: boolean;
  supportsPasswordUsers: boolean;
  supportsApiKeys: boolean;
  spaces: SpaceInfo[];
  apiKeys: ManagedApiKeyInfo[];
}

export interface PluginSpec {
  id: string;
  displayName: string;
  assembly: string;
  required: boolean;
  version: string | null;
  webEntry: string | null;
}

export interface PluginDeclaration {
  nodes: unknown[];
  dataTypes: string[];
  commands: string[];
  tasks: unknown[];
  pages: unknown[];
}

export interface PluginRecord {
  spec: PluginSpec;
  enabled: boolean;
  settingsJson: string;
  declaration: PluginDeclaration;
}

export interface PluginView {
  saved: PluginRecord;
  availability: string;
  activation: string;
  reason: string | null;
}

export interface PluginTaskView {
  pluginId: string;
  taskId: string;
  state: string;
  detail: string | null;
  workflows: string[];
}

export interface PluginsResponse {
  discoveryError: string | null;
  plugins: PluginView[];
  tasks: PluginTaskView[];
}

export interface PluginToggleResponse {
  pluginId: string;
  enabled: boolean;
  restartRequired: boolean;
}

export interface PluginSettingsResponse {
  pluginId: string;
  restartRequired: boolean;
}

export interface FsEntry {
  displayName: string;
  path: string;
}

export interface FsBrowseResponse {
  path: string | null;
  parent: string | null;
  home: string | null;
  entries: FsEntry[];
}

export type AuthorizationFlowStatus = 'pending' | 'approved' | 'denied' | 'cancelled' | 'expired';

export interface AuthorizationFlowInfo {
  flowId: string;
  status: AuthorizationFlowStatus;
  resourceUri: string;
  mode: string;
  denied: boolean;
  requesterPrincipalId: string;
  requesterDisplayName: string;
  targetSubject: string;
  subjectKind: 'principal' | 'group';
  reason: string | null;
  resolutionNote: string | null;
  externalUri: string | null;
  createTime: string;
  updateTime: string;
  resolveTime: string | null;
  resolver: string | null;
}

export interface InitiateAuthorizationFlowInput {
  resourceUri: string;
  mode: Exclude<AccessGrantMode, 'none'>;
  targetSubject?: string;
  subjectKind?: 'principal' | 'group';
  denied?: boolean;
  reason?: string;
  metadata?: Readonly<Record<string, string>>;
}
