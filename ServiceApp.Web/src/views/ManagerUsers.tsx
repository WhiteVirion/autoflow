import { useEffect, useState, type FormEvent } from 'react'
import { ApiError, api } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { ErrorState, LoadingState, PageHeader } from '../components/AppShell'
import type { User } from '../types'

export function ManagerUsers() {
  const { session, handleUnauthorized } = useAuth()
  const [users, setUsers] = useState<User[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [form, setForm] = useState({ login: '', name: '', password: '', isManager: false })

  async function loadUsers() {
    if (!session) return
    setLoading(true); setError('')
    try { setUsers(await api.getUsers(session.accessToken)) }
    catch (caught) { if (caught instanceof ApiError && caught.status === 401) handleUnauthorized(); else setError(caught instanceof Error ? caught.message : 'Не удалось загрузить пользователей.') }
    finally { setLoading(false) }
  }
  useEffect(() => { void loadUsers() }, [session])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!session) return
    setSubmitting(true); setFormError('')
    try { await api.createUser(session.accessToken, form); setForm({ login: '', name: '', password: '', isManager: false }); await loadUsers() }
    catch (caught) { if (caught instanceof ApiError && caught.status === 401) handleUnauthorized(); else setFormError(caught instanceof Error ? caught.message : 'Не удалось создать пользователя.') }
    finally { setSubmitting(false) }
  }

  return <>
    <PageHeader eyebrow="Рабочая область менеджера" title="Сотрудники" description="Создавайте учётные записи для входа в систему СТО." />
    <div className="manager-grid"><section className="panel compact-panel"><div className="panel-heading"><div><div className="eyebrow">Новая учётная запись</div><h2>Добавить пользователя</h2></div></div><form className="stack-form" onSubmit={handleSubmit}>{formError && <div className="form-alert">{formError}</div>}<label>Имя и фамилия<input value={form.name} onChange={(event) => setForm({ ...form, name: event.target.value })} required /></label><label>Логин<input value={form.login} onChange={(event) => setForm({ ...form, login: event.target.value })} minLength={3} required /></label><label>Временный пароль<input type="password" value={form.password} onChange={(event) => setForm({ ...form, password: event.target.value })} minLength={8} required /></label><label className="checkbox-label"><input type="checkbox" checked={form.isManager} onChange={(event) => setForm({ ...form, isManager: event.target.checked })} /><span><strong>Роль менеджера</strong><small>Даёт доступ к этому разделу и отчётам.</small></span></label><button className="button button-primary button-wide" disabled={submitting}>{submitting ? 'Создание…' : 'Создать учётную запись'}</button></form></section><section className="panel"><div className="panel-heading"><div><div className="eyebrow">Справочник</div><h2>Пользователи</h2></div><span className="count-pill">{users.length}</span></div>{loading ? <LoadingState label="Загрузка пользователей…" /> : error ? <ErrorState message={error} onRetry={() => void loadUsers()} /> : users.length === 0 ? <div className="empty-state"><strong>Пользователи не найдены</strong><span>Создайте первую учётную запись с помощью формы.</span></div> : <div className="table-wrap"><table><thead><tr><th>Имя</th><th>Логин</th><th>Роль</th></tr></thead><tbody>{users.map((user) => <tr key={user.id}><td><strong>{user.name}</strong></td><td className="muted">{user.login}</td><td><span className={`badge ${user.isManager ? 'badge-manager' : 'badge-neutral'}`}>{user.isManager ? 'Менеджер' : 'Сотрудник'}</span></td></tr>)}</tbody></table></div>}</section></div>
  </>
}
