export interface WebStatusResponse {
  accessEnabled: boolean;
  clusterId: string;
}

export interface WorkspaceGrant {
  uri: string;
  canRead: boolean;
  canWrite: boolean;
}

export interface SessionSummary {
  username: string;
  account: string;
  expiresAt: string | null;
  ownsAccount: boolean;
  canManageOperations: boolean;
  grants: WorkspaceGrant[];
}

export interface PluginPageDescriptor {
  id: string;
  title: string;
  icon: string | null;
  order: number;
}

export interface WebPluginSummary {
  pluginId: string;
  name: string;
  version: string | null;
  entryUrl: string | null;
  styleUrl: string | null;
  pages: PluginPageDescriptor[];
}

export interface WebPageSummary {
  pluginId: string;
  id: string;
  title: string;
  icon: string | null;
  order: number;
  entryUrl: string | null;
  styleUrl: string | null;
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
  plugins: WebPluginSummary[];
  pages: WebPageSummary[];
  cluster: ClusterSummary;
}

export interface AuthenticateUserResponse {
  token: string;
  account: string;
  expireTime?: string | null;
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
  name: string;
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

export interface PipelineNode {
  id: string;
  type: string;
  settings: Record<string, unknown>;
  pluginId?: string | null;
  requires?: string[] | null;
}

export interface PipelineEdge {
  source: string;
  sourcePort: string;
  target: string;
  targetPort: string;
}

export interface PipelineDefinition {
  name: string;
  nodes: PipelineNode[];
  edges: PipelineEdge[];
  bufferCapacity?: number;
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
  connections: PipelineEdge[];
  unavailablePeers: Record<string, string>;
}

export interface WorkflowDescription {
  name: string;
  definition: PipelineDefinition;
  executable: boolean;
  problems: WorkflowProblem[];
  plan: WorkflowPlan | null;
}

export interface WorkflowsListResponse {
  nodes: WorkflowNodeDescriptor[];
  workflows: WorkflowDescription[];
}

export interface NodeProgressItem {
  nodeId: string;
  state: string;
  messageKey?: string | null;
  missingPorts?: string[] | null;
  instance?: string | null;
  detail?: string | null;
  reference?: unknown;
}

export interface WorkflowExecuteOutput {
  reference: unknown;
  payload: unknown;
}

export interface WorkflowExecuteResponse {
  name: string;
  outputs: WorkflowExecuteOutput[];
  progress: NodeProgressItem[];
}

export type CapabilityParameterKind = 'text' | 'number' | 'boolean' | 'enum' | 'secret';

export interface CapabilityParameter {
  name: string;
  kind: CapabilityParameterKind;
  optional: boolean;
  defaultValue: unknown;
  choices: string[] | null;
  valueType: string;
}

export interface CapabilityAction {
  name: string;
  description: string;
  dataLossNotice: string | null;
  parameters: CapabilityParameter[];
}

export interface CapabilityGroup {
  name: string;
  actions: CapabilityAction[];
}

export interface CapabilitiesResponse {
  groups: CapabilityGroup[];
}

export interface CapabilityExecuteResponse {
  ok: boolean;
  result: unknown;
  outputs: unknown[];
  notifications: string[];
}

export interface DaoCapability {
  mode: string;
  contract: string;
  instance: string;
  backend: string;
}

export interface DaoRequirement {
  name: string;
  mode: string;
  contract: string;
  instance: string;
  backend: string | null;
}

export interface DaoTable {
  namespace: string;
  name: string;
}

export interface DeclaredTask {
  id: string;
  workflows: string[];
}

export interface PluginSpec {
  id: string;
  name: string;
  assembly: string;
  required: boolean;
  version: string | null;
  webEntry: string | null;
}

export interface PluginDeclaration {
  nodes: unknown[];
  dataTypes: string[];
  commands: string[];
  tasks: DeclaredTask[];
  hasCleanup: boolean;
  hasUninstall: boolean;
  daoOffers?: DaoCapability[];
  daoRequirements?: DaoRequirement[];
  pages?: PluginPageDescriptor[];
}

export interface PluginRecord {
  spec: PluginSpec;
  enabled: boolean;
  settings: Record<string, unknown>;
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
  declaration: DeclaredTask;
  state: string;
  reason: string | null;
}

export interface PluginsResponse {
  discoveryError: string | null;
  plugins: PluginView[];
  tasks: PluginTaskView[];
}

export interface DaoPublication {
  provider: string;
  capability: DaoCapability;
}

export interface DaoPluginRequirement {
  plugin: string;
  daoRequirements: DaoRequirement[];
  daoOffers: DaoCapability[];
  activation: string;
  reason: string | null;
}

export interface RetentionRecord {
  owner: string;
  requirement: DaoRequirement;
  table: DaoTable;
  enabled: boolean;
  lastCleaned: string | null;
  lastDeleted: number;
  lastError: string | null;
}

export interface RetentionView {
  saved: RetentionRecord;
  state: string;
  reason: string | null;
}

export interface DaoResponse {
  cleanupNotice: string;
  providers: DaoPublication[];
  requirements: DaoPluginRequirement[];
  retention: RetentionView[];
}

export interface FsEntry {
  name: string;
  path: string;
}

export interface FsBrowseResponse {
  path: string | null;
  parent: string | null;
  home: string | null;
  entries: FsEntry[];
}
