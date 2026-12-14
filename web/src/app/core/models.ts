export type Role = 'Citizen' | 'Staff';
export type RequestStatus = 'Open' | 'Assigned' | 'InProgress' | 'Resolved' | 'Closed';
export type Priority = 'Low' | 'Medium' | 'High' | 'Critical';
export type TriageStatus = 'Pending' | 'Completed' | 'Failed' | 'Manual';

export const STATUSES: RequestStatus[] = ['Open', 'Assigned', 'InProgress', 'Resolved', 'Closed'];
export const PRIORITIES: Priority[] = ['Low', 'Medium', 'High', 'Critical'];

export interface User {
  id: number;
  email: string;
  fullName: string;
  role: Role;
  departmentId: number | null;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: User;
}

export interface ServiceRequest {
  id: number;
  title: string;
  description: string;
  location: string;
  status: RequestStatus;
  priority: Priority | null;
  triageStatus: TriageStatus;
  categoryId: number | null;
  categoryName: string | null;
  departmentId: number | null;
  departmentName: string | null;
  citizenId: number;
  citizenName: string;
  assignedToUserId: number | null;
  assignedToName: string | null;
  createdAt: string;
  updatedAt: string;
  resolvedAt: string | null;
}

export interface HistoryEntry {
  id: number;
  action: string;
  oldValue: string | null;
  newValue: string | null;
  changedByUserId: number | null;
  changedByName: string | null;
  note: string | null;
  createdAt: string;
}

export interface ToolTraceItem {
  tool: string;
  arguments: Record<string, unknown>;
  result: string;
}

export interface TriageResult {
  id: number;
  succeeded: boolean;
  categoryName: string | null;
  priority: Priority | null;
  departmentName: string | null;
  reasoning: string | null;
  confidence: number | null;
  toolTrace: ToolTraceItem[];
  model: string | null;
  iterations: number | null;
  durationMs: number;
  wasOverridden: boolean;
  overrideReason: string | null;
  error: string | null;
  createdAt: string;
}

export interface RequestDetail {
  request: ServiceRequest;
  history: HistoryEntry[];
  /** Latest AI triage run (staff only; null for citizens). */
  triage: TriageResult | null;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface RequestQuery {
  status?: RequestStatus | null;
  departmentId?: number | null;
  priority?: Priority | null;
  assignedToUserId?: number | null;
  page: number;
  pageSize: number;
}

export interface CreateRequest {
  title: string;
  description: string;
  location: string;
}

export interface Classification {
  categoryId: number;
  priority: Priority;
  departmentId: number;
  note?: string | null;
}

export interface Category {
  id: number;
  name: string;
  defaultDepartmentId: number;
}

export interface Department {
  id: number;
  name: string;
}

export interface StaffUser {
  id: number;
  fullName: string;
  email: string;
  departmentId: number | null;
  departmentName: string | null;
}

export interface CountItem {
  key: string;
  count: number;
}

export interface DashboardStats {
  byStatus: CountItem[];
  byDepartment: CountItem[];
  byPriority: CountItem[];
  total: number;
  unassignedOpen: number;
  avgResolutionHours: number | null;
}

export interface Citation {
  marker: number;
  documentId: string;
  filename: string;
  page: number;
  snippet: string;
  score: number;
}

export interface AskResponse {
  found: boolean;
  answer: string;
  mode: 'generative' | 'extractive' | 'none';
  citations: Citation[];
}

export interface PolicyDocument {
  documentId: string;
  filename: string;
  pages: number;
  chunks: number;
  uploadedAt: string;
  duplicate?: boolean | null;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}
