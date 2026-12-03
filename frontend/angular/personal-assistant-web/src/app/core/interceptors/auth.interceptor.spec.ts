import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http'
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing'
import { TestBed } from '@angular/core/testing'
import { provideRouter, Router } from '@angular/router'
import { authInterceptor } from './auth.interceptor'

const TOKEN_KEY = 'personal_assistant_token'

describe('authInterceptor', () => {
  let http: HttpClient
  let backend: HttpTestingController
  let navigate: jasmine.Spy
  let previousToken: string | null

  beforeEach(() => {
    previousToken = localStorage.getItem(TOKEN_KEY)
    localStorage.setItem(TOKEN_KEY, 'token')
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    })
    http = TestBed.inject(HttpClient)
    backend = TestBed.inject(HttpTestingController)
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true)
  })

  afterEach(() => {
    backend.verify()
    if (previousToken === null) {
      localStorage.removeItem(TOKEN_KEY)
    } else {
      localStorage.setItem(TOKEN_KEY, previousToken)
    }
  })

  function request(url: string) {
    http.get(url).subscribe({ error: () => {} })
    return backend.expectOne(url)
  }

  function fail(url: string, status: number) {
    request(url).flush('', { status, statusText: 'Error' })
  }

  it('sends the token', () => {
    const pending = request('/api/goals')

    expect(pending.request.headers.get('Authorization')).toBe('Bearer token')
    pending.flush([])
  })

  it('ends the session on 401', () => {
    fail('/api/goals', 401)

    expect(localStorage.getItem(TOKEN_KEY)).toBeNull()
    expect(navigate).toHaveBeenCalledOnceWith(['/login'], { queryParams: { expired: 1 } })
  })

  it('logs out once when parallel requests fail', () => {
    const first = request('/api/goals')
    const second = request('/api/loans')

    first.flush('', { status: 401, statusText: 'Unauthorized' })
    second.flush('', { status: 401, statusText: 'Unauthorized' })

    expect(navigate).toHaveBeenCalledTimes(1)
  })

  it('keeps the session when a sign-in attempt is rejected', () => {
    fail('/api/auth/login', 401)
    fail('/api/auth/google', 401)

    expect(navigate).not.toHaveBeenCalled()
  })

  it('keeps the session on other errors', () => {
    fail('/api/goals', 400)

    expect(localStorage.getItem(TOKEN_KEY)).toBe('token')
    expect(navigate).not.toHaveBeenCalled()
  })
})
