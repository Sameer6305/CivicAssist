import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

export interface GraphQLErrorItem {
  message: string;
  path?: (string | number)[];
  extensions?: { code?: string; [key: string]: unknown };
}

/** Thrown when a GraphQL response contains an `errors` array (HTTP status is still 200). */
export class GraphQLRequestError extends Error {
  constructor(readonly errors: GraphQLErrorItem[]) {
    super(errors.map((e) => e.message).join(' '));
    this.name = 'GraphQLRequestError';
  }

  get code(): string | undefined {
    return this.errors[0]?.extensions?.code;
  }
}

/** Minimal GraphQL client: POST { query, variables } to /graphql over the same HttpClient (so the JWT interceptor applies). */
@Injectable({ providedIn: 'root' })
export class GraphQLService {
  private readonly http = inject(HttpClient);

  query<T>(query: string, variables: Record<string, unknown> = {}): Observable<T> {
    return this.http
      .post<{ data?: T; errors?: GraphQLErrorItem[] }>('/graphql', { query, variables })
      .pipe(
        map((res) => {
          if (res.errors?.length) throw new GraphQLRequestError(res.errors);
          return res.data as T;
        }),
      );
  }
}
