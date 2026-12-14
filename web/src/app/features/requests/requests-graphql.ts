import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { GraphQLService } from '../../core/graphql.service';
import { Priority, RequestStatus, TriageStatus } from '../../core/models';

/** One row of the requests table (shape shared by the REST and GraphQL data sources). */
export interface RequestRow {
  id: number;
  title: string;
  location: string;
  status: RequestStatus;
  priority: Priority | null;
  triageStatus: TriageStatus;
  categoryName: string | null;
  departmentName: string | null;
  assignedToName: string | null;
  citizenName: string;
  createdAt: string;
}

export interface RequestPage {
  rows: RequestRow[];
  total: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
  startCursor: string | null;
  endCursor: string | null;
}

export type SortField = 'id' | 'title' | 'status' | 'createdAt';
export type SortDirection = 'ASC' | 'DESC';

export interface StaffRequestQuery {
  status: RequestStatus | null;
  departmentId: number | null;
  priority: Priority | null;
  search: string;
  sort: { field: SortField; direction: SortDirection } | null;
  pageSize: number;
  /** Cursor paging: move forward after endCursor, or backward before startCursor. */
  cursor: { after: string } | { before: string } | null;
}

export const REQUESTS_QUERY = `
  query Requests(
    $first: Int, $after: String, $last: Int, $before: String,
    $where: ServiceRequestFilterInput, $order: [ServiceRequestSortInput!]
  ) {
    requests(first: $first, after: $after, last: $last, before: $before, where: $where, order: $order) {
      totalCount
      pageInfo { hasNextPage hasPreviousPage startCursor endCursor }
      nodes {
        id title location status priority triageStatus createdAt
        category { name }
        department { name }
        assignedTo { fullName }
        citizen { fullName }
      }
    }
  }`;

interface RequestsResponse {
  requests: {
    totalCount: number;
    pageInfo: { hasNextPage: boolean; hasPreviousPage: boolean; startCursor: string | null; endCursor: string | null };
    nodes: {
      id: number;
      title: string;
      location: string;
      status: RequestStatus;
      priority: Priority | null;
      triageStatus: TriageStatus;
      createdAt: string;
      category: { name: string } | null;
      department: { name: string } | null;
      assignedTo: { fullName: string } | null;
      citizen: { fullName: string };
    }[];
  };
}

/** Translates the table's filter state into a Hot Chocolate `where` input. */
export function buildWhere(q: Pick<StaffRequestQuery, 'status' | 'departmentId' | 'priority' | 'search'>) {
  const and: Record<string, unknown>[] = [];
  if (q.status) and.push({ status: { eq: q.status } });
  if (q.departmentId !== null) and.push({ departmentId: { eq: q.departmentId } });
  if (q.priority) and.push({ priority: { eq: q.priority } });
  const term = q.search.trim();
  if (term) and.push({ or: [{ title: { contains: term } }, { location: { contains: term } }] });
  return and.length ? { and } : null;
}

export function buildVariables(q: StaffRequestQuery): Record<string, unknown> {
  const paging =
    q.cursor && 'before' in q.cursor
      ? { last: q.pageSize, before: q.cursor.before }
      : { first: q.pageSize, after: q.cursor?.after ?? null };
  return {
    ...paging,
    where: buildWhere(q),
    order: q.sort ? [{ [q.sort.field]: q.sort.direction }] : null,
  };
}

@Injectable({ providedIn: 'root' })
export class RequestsGraphQL {
  private readonly gql = inject(GraphQLService);

  load(q: StaffRequestQuery): Observable<RequestPage> {
    return this.gql.query<RequestsResponse>(REQUESTS_QUERY, buildVariables(q)).pipe(
      map(({ requests }) => ({
        total: requests.totalCount,
        ...requests.pageInfo,
        rows: requests.nodes.map((n) => ({
          id: n.id,
          title: n.title,
          location: n.location,
          status: n.status,
          priority: n.priority,
          triageStatus: n.triageStatus,
          createdAt: n.createdAt,
          categoryName: n.category?.name ?? null,
          departmentName: n.department?.name ?? null,
          assignedToName: n.assignedTo?.fullName ?? null,
          citizenName: n.citizen.fullName,
        })),
      })),
    );
  }
}
