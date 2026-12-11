import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.token ? true : inject(Router).createUrlTree(['/login']);
};

export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.token ? inject(Router).parseUrl(auth.homeUrl()) : true;
};

export const staffGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isStaff() ? true : inject(Router).parseUrl(auth.homeUrl());
};

export const citizenGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return !auth.isStaff() ? true : inject(Router).parseUrl(auth.homeUrl());
};
