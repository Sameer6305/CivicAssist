import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatToolbarModule } from '@angular/material/toolbar';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatToolbarModule, MatButtonModule, MatIconModule],
  template: `
    <mat-toolbar class="!bg-[var(--mat-sys-primary)] !text-[var(--mat-sys-on-primary)] sticky top-0 z-10 gap-2">
      <a routerLink="/" class="flex items-center gap-2 mr-6 text-inherit no-underline">
        <mat-icon>account_balance</mat-icon>
        <span class="font-semibold tracking-tight">CivicAssist</span>
      </a>

      <nav class="flex gap-1">
        @if (auth.isStaff()) {
          <a mat-button routerLink="/dashboard" routerLinkActive="nav-active" class="!text-inherit">Dashboard</a>
          <a mat-button routerLink="/requests" routerLinkActive="nav-active" class="!text-inherit">Requests</a>
          <a mat-button routerLink="/documents" routerLinkActive="nav-active" class="!text-inherit">Documents</a>
        } @else {
          <a mat-button routerLink="/requests" routerLinkActive="nav-active" [routerLinkActiveOptions]="{ exact: true }" class="!text-inherit">My requests</a>
          <a mat-button routerLink="/requests/new" routerLinkActive="nav-active" class="!text-inherit">New request</a>
        }
        <a mat-button routerLink="/assistant" routerLinkActive="nav-active" class="!text-inherit">Assistant</a>
      </nav>

      <span class="flex-1"></span>

      @if (auth.user(); as user) {
        <div class="hidden sm:flex flex-col items-end leading-tight mr-2">
          <span class="text-sm font-medium">{{ user.fullName }}</span>
          <span class="text-xs opacity-80">{{ user.role }}</span>
        </div>
      }
      <button mat-icon-button (click)="auth.logout()" aria-label="Log out" title="Log out">
        <mat-icon>logout</mat-icon>
      </button>
    </mat-toolbar>

    <main class="mx-auto max-w-7xl p-4 sm:p-6">
      <router-outlet />
    </main>
  `,
  styles: `
    .nav-active {
      background: color-mix(in srgb, currentColor 15%, transparent);
    }
  `,
})
export class Shell {
  protected readonly auth = inject(AuthService);
}
