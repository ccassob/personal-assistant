import { HttpClient } from '@angular/common/http'
import { Injectable } from '@angular/core'
import { API_BASE } from '../../../constants'

export interface WorkoutSet {
  reps: number | null
  seconds: number | null
  weight: number | null
}

export interface WorkoutExercise {
  name: string
  unit: 'lb' | 'kg'
  sets: WorkoutSet[]
  volume?: number
  seconds?: number
}

export interface WorkoutSessionRequest {
  exercises: WorkoutExercise[]
  date: string
  type: string
  muscleGroups: string[]
  durationMinutes: number | null
  effort: number
  notes: string
}

export interface WorkoutSession extends WorkoutSessionRequest {
  id: number
  durationMinutes: number
  load: number
}

export interface CheckInRequest {
  sleepHours: number | null
  sleepQuality: number
  soreness: number
  fatigue: number
  stress: number
  restingHeartRate: number | null
  sickOrInjured: boolean
}

export interface Readiness {
  date: string
  hasCheckIn: boolean
  score: number | null
  level: 'Green' | 'Yellow' | 'Red' | 'Unknown'
  wellnessScore: number | null
  loadScore: number | null
  restScore: number | null
  reasons: string[]
}

export interface WeeklyLoad {
  from: string
  to: string
  load: number
  sessions: number
}

export const READINESS_LEVELS = {
  Green: { label: 'Entrena normal o fuerte', color: '#198754' },
  Yellow: { label: 'Entrena suave o cambia de músculo', color: '#e0a800' },
  Red: { label: 'Descansa', color: '#dc3545' },
  Unknown: { label: 'Haz tu check-in', color: '#6c757d' },
}

@Injectable({ providedIn: 'root' })
export class WorkoutService {
  private url = `${API_BASE}/api/workouts`
  constructor(private http: HttpClient) {}

  getSessions(from: string) { return this.http.get<WorkoutSession[]>(`${this.url}/sessions`, { params: { from } }) }
  createSession(body: WorkoutSessionRequest) { return this.http.post<WorkoutSession>(`${this.url}/sessions`, body) }
  updateSession(id: number, body: WorkoutSessionRequest) { return this.http.put<WorkoutSession>(`${this.url}/sessions/${id}`, body) }
  deleteSession(id: number) { return this.http.delete<void>(`${this.url}/sessions/${id}`) }
  getCheckIn(date: string) { return this.http.get<CheckInRequest | null>(`${this.url}/checkins/${date}`) }
  saveCheckIn(date: string, body: CheckInRequest) { return this.http.put<CheckInRequest>(`${this.url}/checkins/${date}`, body) }
  getReadiness(date: string) { return this.http.get<Readiness>(`${this.url}/readiness`, { params: { date } }) }
  getWeeklyLoad(date: string) { return this.http.get<WeeklyLoad[]>(`${this.url}/weekly-load`, { params: { date } }) }
}
