import type { AuthUser, LoginResponse, Report, ServiceRequest, User } from '../types'

const API_BASE_URL = (import.meta.env.VITE_API_URL ?? '').replace(/\/+$/, '')

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
  ) {
    super(message)
    this.name = 'ApiError'
  }
}

const knownErrors: Record<string, string> = {
  'A user with this login already exists.': 'Пользователь с таким логином уже существует.',
  'The service request has linked reports.': 'С заявкой связаны отчёты.',
  'The referenced service request does not exist.': 'Указанная заявка не существует.',
}

const fields: Record<string, string> = {
  Login: 'Логин', Password: 'Пароль', Name: 'Имя', ClientName: 'Имя клиента',
  Vehicle: 'Автомобиль', ProblemDescription: 'Описание проблемы', EmployeeName: 'Имя сотрудника',
  Services: 'Выполненные работы', ReportDate: 'Дата отчёта', ServiceRequestId: 'Номер заявки',
}

async function readErrorMessage(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as { message?: unknown; errors?: Record<string, unknown> }
    if (typeof body.message === 'string' && Object.hasOwn(knownErrors, body.message)) return knownErrors[body.message]
    if (body.errors && typeof body.errors === 'object') {
      const messages = Object.entries(body.errors).flatMap(([key, value]) => {
        const keyName = key.split('.').pop() ?? ''
        const field = Object.entries(fields).find(([name]) => name.toLowerCase() === keyName.toLowerCase())?.[1] ?? 'Поле'
        if (!Array.isArray(value)) return []
        return value.map((message: unknown) => {
          if (typeof message !== 'string') return `${field}: проверьте значение.`
          if (/\bis required\./i.test(message)) return `${field}: обязательное поле.`
          const length = message.match(/(?:maximum length of|maximum length of '|maximum length of )\s*(\d+)/i)
          if (length) return `${field}: максимальная длина — ${length[1]}.`
          return `${field}: проверьте значение.`
        })
      })
      if (messages.length) return messages.join(' ')
    }
  } catch {
    // The response may have no JSON body.
  }
  if (response.status >= 500) return `Ошибка сервера (${response.status}).`
  if (response.status === 401) return 'Необходим вход в систему.'
  if (response.status === 403) return 'Недостаточно прав для выполнения операции.'
  if (response.status === 404) return 'Запрашиваемые данные не найдены.'
  if (response.status === 409) return 'Операция вызвала конфликт данных.'
  if (response.status === 400) return 'Проверьте введённые данные.'
  return `Не удалось выполнить запрос (${response.status}).`
}

async function request<T>(path: string, init: RequestInit = {}, token?: string): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')
  if (token) headers.set('Authorization', `Bearer ${token}`)

  let response: Response
  try {
    response = await fetch(`${API_BASE_URL}${path}`, { ...init, headers })
  } catch {
    throw new Error('Не удалось подключиться к серверу.')
  }
  if (!response.ok) throw new ApiError(response.status, await readErrorMessage(response))
  if (response.status === 204) return undefined as T
  try {
    return (await response.json()) as T
  } catch {
    throw new Error('Сервер вернул некорректный ответ.')
  }
}

export const api = {
  login(login: string, password: string) {
    return request<LoginResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ login, password }),
    })
  },

  getStatus() {
    return request<{ status: string; database: string; utcTime: string }>('/api/status')
  },

  getServiceRequests() {
    return request<ServiceRequest[]>('/api/service-requests')
  },

  createServiceRequest(input: {
    clientName: string
    problemDescription: string
    vehicle: string
    isUrgent: boolean
    requestedAt: string | null
  }) {
    return request<ServiceRequest>('/api/service-requests', {
      method: 'POST',
      body: JSON.stringify(input),
    })
  },

  getUsers(token: string) {
    return request<User[]>('/api/users', {}, token)
  },

  createUser(
    token: string,
    input: { login: string; name: string; password: string; isManager: boolean },
  ) {
    return request<User>('/api/users', { method: 'POST', body: JSON.stringify(input) }, token)
  },

  getReports(token: string) {
    return request<Report[]>('/api/reports', {}, token)
  },

  createReport(
    token: string,
    input: { employeeName: string; services: string; reportDate: string | null; serviceRequestId: number | null },
  ) {
    return request<Report>('/api/reports', { method: 'POST', body: JSON.stringify(input) }, token)
  },
}

export type { AuthUser }
