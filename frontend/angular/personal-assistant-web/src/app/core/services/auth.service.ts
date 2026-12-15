import { Injectable } from '@angular/core'
import { HttpClient } from '@angular/common/http'
import { Router } from '@angular/router'
import { tap, timeout } from 'rxjs/operators'
import { API_BASE } from '../../constants'

interface JwtPayload {
  'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier'?: string
  'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'?: string
  'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'?: string
  sub?: string
  email?: string
  name?: string
  exp: number
}

export interface SecurityEventPage {
  items: SecurityEvent[]
  total: number
  page: number
  pageSize: number
  totalPages: number
}

export interface SecurityEvent {
  id: number
  userName: string | null
  email: string | null
  type: string
  occurredAt: string
  ipAddress: string | null
  userAgent: string | null
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly TOKEN_KEY = 'personal_assistant_token'
  private readonly REQUEST_TIMEOUT_MS = 45_000

  constructor(private http: HttpClient, private router: Router) {}

  login(email: string, password: string) {
    return this.http.post<{ token: string }>(`${API_BASE}/api/auth/login`, { email, password })
      .pipe(
        timeout(this.REQUEST_TIMEOUT_MS),
        tap(r => localStorage.setItem(this.TOKEN_KEY, r.token)),
      )
  }

  register(email: string, password: string, displayName: string) {
    return this.http.post<{ token: string }>(`${API_BASE}/api/auth/register`, { email, password, displayName })
      .pipe(
        timeout(this.REQUEST_TIMEOUT_MS),
        tap(r => localStorage.setItem(this.TOKEN_KEY, r.token)),
      )
  }

  getLoginConfig() {
    return this.http.get<{ clientId: string; registrationEnabled: boolean }>(`${API_BASE}/api/auth/google/config`)
      .pipe(timeout(this.REQUEST_TIMEOUT_MS))
  }

  loginWithGoogle(credential: string) {
    return this.http.post<{ token: string }>(`${API_BASE}/api/auth/google`, { credential })
      .pipe(
        timeout(this.REQUEST_TIMEOUT_MS),
        tap(r => localStorage.setItem(this.TOKEN_KEY, r.token)),
      )
  }

  getPasswordStatus() {
    return this.http.get<{ hasPassword: boolean }>(`${API_BASE}/api/auth/password`)
      .pipe(timeout(this.REQUEST_TIMEOUT_MS))
  }

  changePassword(currentPassword: string, newPassword: string) {
    return this.http.post<void>(`${API_BASE}/api/auth/password`, { currentPassword, newPassword })
      .pipe(timeout(this.REQUEST_TIMEOUT_MS))
  }

  getSecurityEvents(page = 1, pageSize = 20) {
    return this.http.get<SecurityEventPage>(`${API_BASE}/api/auth/security-events`, { params: { page, pageSize } })
      .pipe(timeout(this.REQUEST_TIMEOUT_MS))
  }

  logout(reason?: 'expired') {
    localStorage.removeItem(this.TOKEN_KEY)
    if (reason) {
      this.router.navigate(['/login'], { queryParams: { [reason]: 1 } })
    } else {
      this.router.navigate(['/login'])
    }
  }

  get token(): string | null {
    return localStorage.getItem(this.TOKEN_KEY)
  }

  get isLoggedIn(): boolean {
    const t = this.token
    if (!t) return false
    return !this.isTokenExpired(t)
  }

  get userEmail(): string {
    const p = this.decodePayload()
    return p?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'] ?? p?.email ?? ''
  }

  get userName(): string {
    const p = this.decodePayload()
    return p?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'] ?? p?.name ?? ''
  }

  get userId(): string {
    const p = this.decodePayload()
    return p?.['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier'] ?? p?.sub ?? ''
  }

  private decodePayload(): JwtPayload | null {
    const t = this.token
    if (!t) return null
    try {
      const payload = t.split('.')[1]
      return JSON.parse(atob(payload.replace(/-/g, '+').replace(/_/g, '/')))
    } catch {
      return null
    }
  }

  private isTokenExpired(token: string): boolean {
    try {
      const payload = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')))
      return payload.exp * 1000 < Date.now()
    } catch {
      return true
    }
  }
}
