import { HttpClient } from '@angular/common/http'
import { Injectable } from '@angular/core'
import { API_BASE } from '../../../constants'

export interface CycleLog {
  date: string
  flow: string
  breastTenderness: number
  basalTemp: number | null
  cervicalMucus: string
  lhTest: string
  intercourse: string
  notes: string
}

export type CycleLogRequest = Omit<CycleLog, 'date'>

export interface CycleDay {
  date: string
  state: 'Period' | 'Fertile' | 'Caution' | 'Safe' | 'Unknown'
  isPredicted: boolean
  isOvulation: boolean
  ovulationConfirmed: boolean
  isPeriodStart: boolean
  cycleDay: number | null
  hint: string | null
  warning: boolean
  log: CycleLog | null
}

export interface CycleSummary {
  today: string
  todayState: string
  cycleDay: number | null
  nextPeriodStart: string | null
  nextPeriodEarliest: string | null
  nextPeriodLatest: string | null
  nextOvulation: string | null
  nextOvulationConfirmed: boolean
  fertileWindowStart: string | null
  fertileWindowEnd: string | null
  averageCycleLength: number
  cycleLengthDeviation: number
  cycleCount: number
  confidence: string
  hint: string | null
}

@Injectable({ providedIn: 'root' })
export class FertilityService {
  private url = `${API_BASE}/api/fertility`
  constructor(private http: HttpClient) {}

  getCalendar(month: number, year: number, today: string) {
    return this.http.get<CycleDay[]>(`${this.url}/calendar`, { params: { month, year, today } })
  }
  getSummary(today: string) { return this.http.get<CycleSummary>(`${this.url}/summary`, { params: { today } }) }
  getLogs(from?: string, to?: string) {
    const params: Record<string, string> = {}
    if (from) params['from'] = from
    if (to) params['to'] = to
    return this.http.get<CycleLog[]>(`${this.url}/logs`, { params })
  }
  saveLog(date: string, log: CycleLogRequest) { return this.http.put<CycleLog>(`${this.url}/logs/${date}`, log) }
  deleteLog(date: string) { return this.http.delete<void>(`${this.url}/logs/${date}`) }
}
