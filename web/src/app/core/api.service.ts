import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import {
  AskResponse,
  Category,
  Classification,
  CreateRequest,
  DashboardStats,
  Department,
  PagedResult,
  PolicyDocument,
  RequestDetail,
  RequestQuery,
  RequestStatus,
  ServiceRequest,
  StaffUser,
} from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  // Lookup lists rarely change: fetch once per session and share the result.
  readonly categories$ = this.http.get<Category[]>('/api/categories').pipe(shareReplay(1));
  readonly departments$ = this.http.get<Department[]>('/api/departments').pipe(shareReplay(1));

  listRequests(q: RequestQuery): Observable<PagedResult<ServiceRequest>> {
    return this.http.get<PagedResult<ServiceRequest>>('/api/requests', { params: toParams(q) });
  }

  getRequest(id: number): Observable<RequestDetail> {
    return this.http.get<RequestDetail>(`/api/requests/${id}`);
  }

  createRequest(body: CreateRequest): Observable<ServiceRequest> {
    return this.http.post<ServiceRequest>('/api/requests', body);
  }

  updateStatus(id: number, status: RequestStatus, note?: string | null): Observable<ServiceRequest> {
    return this.http.patch<ServiceRequest>(`/api/requests/${id}/status`, { status, note: note || null });
  }

  assign(id: number, assigneeUserId: number, note?: string | null): Observable<ServiceRequest> {
    return this.http.post<ServiceRequest>(`/api/requests/${id}/assign`, { assigneeUserId, note: note || null });
  }

  classify(id: number, body: Classification): Observable<ServiceRequest> {
    return this.http.put<ServiceRequest>(`/api/requests/${id}/classification`, body);
  }

  retriage(id: number): Observable<ServiceRequest> {
    return this.http.post<ServiceRequest>(`/api/requests/${id}/triage`, null);
  }

  staff(): Observable<StaffUser[]> {
    return this.http.get<StaffUser[]>('/api/staff');
  }

  ask(question: string): Observable<AskResponse> {
    return this.http.post<AskResponse>('/api/assistant/ask', { question });
  }

  documents(): Observable<PolicyDocument[]> {
    return this.http.get<PolicyDocument[]>('/api/documents');
  }

  uploadDocument(file: File): Observable<PolicyDocument> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<PolicyDocument>('/api/documents', form);
  }

  dashboardStats(from?: Date | null): Observable<DashboardStats> {
    return this.http.get<DashboardStats>('/api/dashboard/stats', {
      params: toParams({ from: from?.toISOString() }),
    });
  }
}

function toParams(values: object): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(values)) {
    if (value !== null && value !== undefined && value !== '') params = params.set(key, String(value));
  }
  return params;
}
