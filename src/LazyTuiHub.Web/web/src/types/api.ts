export interface WebStatusResponse {
  accessEnabled: boolean;
  clusterId: string;
}

interface WorkspaceGrant {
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

export interface WebPageSummary {
  pluginId: string;
  id: string;
  title: string;
  icon: string | null;
  order: number;
  entryUrl: string | null;
  styleUrl: string | null;
}

interface ClusterSummary {
  id: string;
  peerCount: number;
}

export interface BootstrapResponse {
  accessEnabled: boolean;
  session: SessionSummary;
  activePluginIds: string[];
  pages: WebPageSummary[];
  cluster: ClusterSummary;
}

export interface AuthenticateUserResponse {
  token: string;
}

interface PrimaryNodeInfo {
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
  instance: string;
  executionMode: string;
}

interface WorkflowPlan {
  nodes: WorkflowPlannedNode[];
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

interface NodeProgressItem {
  nodeId: string;
  state: string;
  messageKey?: string | null;
  instance?: string | null;
  detail?: string | null;
}

export interface WorkflowExecuteResponse {
  name: string;
  outputs: unknown[];
  progress: NodeProgressItem[];
}

type CapabilityParameterKind = 'text' | 'number' | 'boolean' | 'enum' | 'secret';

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

interface CapabilityGroup {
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

interface DaoCapability {
  mode: string;
  contract: string;
  instance: string;
  backend: string;
}

interface DaoRequirement {
  name: string;
  mode: string;
  contract: string;
}

interface DaoTable {
  namespace: string;
  name: string;
}

interface DeclaredTask {
  id: string;
}

interface PluginSpec {
  id: string;
  name: string;
  required: boolean;
  version: string | null;
}

interface PluginDeclaration {
  nodes: unknown[];
  commands: string[];
  hasCleanup: boolean;
  hasUninstall: boolean;
  pages?: unknown[];
}

interface PluginRecord {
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

interface DaoPublication {
  provider: string;
  capability: DaoCapability;
}

interface DaoPluginRequirement {
  plugin: string;
  daoRequirements: DaoRequirement[];
  daoOffers: DaoCapability[];
  activation: string;
}

interface RetentionRecord {
  owner: string;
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

interface FsEntry {
  name: string;
  path: string;
}

export interface FsBrowseResponse {
  path: string | null;
  parent: string | null;
  home: string | null;
  entries: FsEntry[];
}
