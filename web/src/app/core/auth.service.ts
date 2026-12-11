import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, map, tap } from 'rxjs';
import { LoginResponse, User } from './models';

const STORAGE_KEY = 'civicassist.session';

interface Session {
  token: string;
  expiresAt: string;
  user: User;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly session = signal<Session | null>(readSession());

  readonly user = computed(() => this.session()?.user ?? null);
  readonly isLoggedIn = computed(() => this.session() !== null);
  readonly isStaff = computed(() => this.user()?.role === 'Staff');

  get token(): string | null {
    const s = this.session();
    if (s && isExpired(s)) {
      this.clear();
      return null;
    }
    return s?.token ?? null;
  }

  login(email: string, password: string): Observable<User> {
    return this.http.post<LoginResponse>('/api/auth/login', { email, password }).pipe(
      tap((res) => {
        const session: Session = { token: res.token, expiresAt: res.expiresAt, user: res.user };
        localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
        this.session.set(session);
      }),
      map((res) => res.user),
    );
  }

  logout(): void {
    this.clear();
    this.router.navigateByUrl('/login');
  }

  homeUrl(): string {
    return this.isStaff() ? '/dashboard' : '/requests';
  }

  private clear(): void {
    localStorage.removeItem(STORAGE_KEY);
    this.session.set(null);
  }
}

function isExpired(s: Session): boolean {
  return new Date(s.expiresAt).getTime() <= Date.now();
}

function readSession(): Session | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return null;
    const s = JSON.parse(raw) as Session;
    return s?.token && !isExpired(s) ? s : null;
  } catch {
    return null;
  }
}
