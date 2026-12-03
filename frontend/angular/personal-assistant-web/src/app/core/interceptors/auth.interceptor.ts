import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http'
import { inject } from '@angular/core'
import { tap } from 'rxjs/operators'
import { AuthService } from '../services/auth.service'

// A 401 from these means the sign-in attempt failed, not that the current session ended.
const SIGN_IN_PATHS = ['/api/auth/login', '/api/auth/google']

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService)
  const token = auth.token
  if (!token) {
    return next(req)
  }

  const authorized = req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
  return next(authorized).pipe(
    tap({
      error: (e) => {
        const rejected = e instanceof HttpErrorResponse && e.status === 401
        const signingIn = SIGN_IN_PATHS.some(path => req.url.endsWith(path))
        // Comparing tokens logs out once for parallel failures and never drops a newer session.
        if (rejected && !signingIn && auth.token === token) {
          auth.logout('expired')
        }
      },
    }),
  )
}
