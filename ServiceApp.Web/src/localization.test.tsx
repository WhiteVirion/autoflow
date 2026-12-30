import { afterEach, describe, expect, it, vi } from 'vitest'
import { renderToStaticMarkup } from 'react-dom/server'
import { AuthProvider } from './auth/AuthContext'
import { PublicDashboard } from './views/PublicDashboard'
import { ManagerUsers } from './views/ManagerUsers'
import { ManagerReports } from './views/ManagerReports'
import { LoginView } from './views/LoginView'
import { api } from './api/client'

const render = (element: React.ReactNode) => {
  vi.stubGlobal('window', { localStorage: { getItem: () => null } })
  return renderToStaticMarkup(<AuthProvider>{element}</AuthProvider>)
}
afterEach(() => vi.unstubAllGlobals())

describe('Русский интерфейс', () => {
  it('показывает переведённые публичные и административные формы', () => {
    expect(render(<PublicDashboard onLogin={() => {}} />)).toContain('Ваше имя')
    expect(render(<LoginView onBack={() => {}} onSuccess={() => {}} />)).toContain('Пароль')
    expect(render(<ManagerUsers />)).toContain('Добавить пользователя')
    expect(render(<ManagerReports />)).toContain('Сохранить отчёт')
  })
  it('переводит известную ошибку сервера', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ message: 'A user with this login already exists.' }), { status: 409 })))
    await expect(api.getServiceRequests()).rejects.toThrow('Пользователь с таким логином уже существует.')
  })
  it('не показывает неизвестную английскую ошибку сервера', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ title: 'Internal Server Error' }), { status: 500 })))
    await expect(api.getServiceRequests()).rejects.toThrow('Ошибка сервера (500).')
  })
  it('переводит ошибки проверки полей вместо общего заголовка', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ title: 'One or more validation errors occurred.', errors: { ClientName: ['The ClientName field is required.'] } }), { status: 400 })))
    await expect(api.getServiceRequests()).rejects.toThrow('Имя клиента: обязательное поле.')
  })
  it('скрывает ошибки разбора некорректного ответа', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('not json', { status: 200 })))
    await expect(api.getServiceRequests()).rejects.toThrow('Сервер вернул некорректный ответ.')
  })
  it('локализует сетевую ошибку', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
    await expect(api.getServiceRequests()).rejects.toThrow('Не удалось подключиться к серверу.')
  })
})
