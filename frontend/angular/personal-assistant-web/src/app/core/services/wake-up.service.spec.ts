import { provideHttpClient } from '@angular/common/http'
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing'
import { TestBed } from '@angular/core/testing'
import { WakeUpService } from './wake-up.service'

describe('WakeUpService', () => {
  let service: WakeUpService
  let backend: HttpTestingController

  beforeEach(() => {
    jasmine.clock().install()
    jasmine.clock().mockDate()
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] })
    service = TestBed.inject(WakeUpService)
    backend = TestBed.inject(HttpTestingController)
  })

  afterEach(() => {
    jasmine.clock().uninstall()
    backend.verify()
  })

  function pending() {
    return backend.expectOne((r) => r.url.endsWith('/api/health/ready?ngsw-bypass=true'))
  }

  function fail(status: number) {
    pending().flush('', { status, statusText: 'Error' })
  }

  it('is ready when the server answers the check', () => {
    service.check()
    pending().flush('Healthy')

    expect(service.state()).toBe('ready')
  })

  it('reports the server asleep without retrying', () => {
    service.check()
    fail(503)
    jasmine.clock().tick(10_000)

    expect(service.state()).toBe('asleep')
  })

  it('reports the server asleep when the check is slow', () => {
    service.check()
    const request = pending()
    jasmine.clock().tick(4_001)

    expect(request.cancelled).toBeTrue()
    expect(service.state()).toBe('asleep')
  })

  it('does not block the app on an unrelated error', () => {
    service.check()
    fail(404)

    expect(service.state()).toBe('ready')
  })

  it('retries while the server is waking up', () => {
    service.wake()
    fail(503)
    expect(service.state()).toBe('waking')

    jasmine.clock().tick(3_001)
    pending().flush('Healthy')

    expect(service.state()).toBe('ready')
  })

  it('gives up after two minutes', () => {
    service.wake()
    fail(502)
    jasmine.clock().tick(3_001)
    jasmine.clock().mockDate(new Date(Date.now() + 120_000))
    fail(502)

    expect(service.state()).toBe('failed')
  })

  it('cancels the request when skipped', () => {
    service.wake()
    const request = pending()
    service.skip()

    expect(request.cancelled).toBeTrue()
    expect(service.state()).toBe('ready')
  })
})
