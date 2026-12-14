import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { GraphQLRequestError } from './graphql.service';
import { ProblemDetails } from './models';

/** Turns an API error (RFC 7807 ProblemDetails) into one readable sentence. */
export function problemMessage(err: unknown): string {
  if (err instanceof GraphQLRequestError) {
    if (err.code === 'AUTH_NOT_AUTHORIZED') return 'You do not have permission to view this data.';
    return err.message;
  }
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) return 'Cannot reach the server. Is the API running?';
    const p = err.error as ProblemDetails | null;
    if (p?.errors) return Object.values(p.errors).flat().join(' ');
    if (p?.detail) return p.detail;
    if (p?.title) return p.title;
  }
  return 'Something went wrong. Please try again.';
}

@Injectable({ providedIn: 'root' })
export class NotifyService {
  private readonly snack = inject(MatSnackBar);

  success(message: string): void {
    this.snack.open(message, 'OK', { duration: 3000 });
  }

  error(err: unknown): void {
    this.errorText(problemMessage(err));
  }

  errorText(message: string): void {
    this.snack.open(message, 'Dismiss', { duration: 6000, panelClass: 'snack-error' });
  }
}
