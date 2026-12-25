import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthContextService } from '../services/auth-context.service';

export const userHeaderInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthContextService);
  const userId = auth.activeUserId();

  if (!userId || req.url.endsWith('/api/directory/users')) {
    return next(req);
  }

  return next(
    req.clone({
      setHeaders: {
        'X-User-Id': userId,
      },
    }),
  );
};
