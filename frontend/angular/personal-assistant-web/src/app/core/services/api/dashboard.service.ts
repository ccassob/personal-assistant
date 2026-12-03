import { HttpClient, HttpParams } from '@angular/common/http'
import { Injectable } from '@angular/core'
import { API_BASE } from '../../../constants'

export interface TrendPoint {
  month: number
  year: number
  label: string
  income: number
  expense: number
  invested: number
}

export interface DashboardSummary {
  totalIncome: number
  totalExpense: number
  totalInvested: number
  netBalance: number
  spendingByCategory: { categoryId: number; categoryName: string; color: string; amount: number }[]
  budgetVsActual: { categoryId: number; categoryName: string; target: number; actual: number }[]
  goals: { id: number; name: string; targetAmount: number; currentAmount: number; status: string }[]
}

export interface TodayBlock<T> {
  total: number
  items: T[]
}

export interface DashboardToday {
  transactions: TodayBlock<{ id: number; description: string; amount: number; type: string; date: string }>
  maintenance: TodayBlock<{ reminderId: number; vehicleName: string; type: string; nextDate: string | null; remainingMileage: number | null; overdue: boolean }>
  pantry: TodayBlock<{ id: number; name: string; quantity: number; unitType: string; expiresAt: string }>
  goals: TodayBlock<{ id: number; name: string; deadline: string; targetAmount: number; currentAmount: number }>
}

@Injectable({ providedIn: 'root' })
export class DashboardService {
  private url = `${API_BASE}/api/dashboard`
  constructor(private http: HttpClient) {}

  getToday(date: string) {
    const params = new HttpParams().set('date', date)
    return this.http.get<DashboardToday>(`${this.url}/today`, { params })
  }

  getSummary(month: number, year: number) {
    const params = new HttpParams().set('month', month).set('year', year)
    return this.http.get<DashboardSummary>(`${this.url}/summary`, { params })
  }

  getTrend(months: number, month: number, year: number) {
    const params = new HttpParams().set('months', months).set('month', month).set('year', year)
    return this.http.get<TrendPoint[]>(`${this.url}/trend`, { params })
  }
}
