import { useEffect, useMemo, useState, type FormEvent } from 'react'
import { ApiError, api } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { ApiStatusPill } from './LoginView'
import { ErrorState, LoadingState, PageHeader } from '../components/AppShell'
import type { ServiceRequest, ServiceRequestStatus } from '../types'

const statusLabels: Record<ServiceRequestStatus, string> = { New: 'Новая', InProgress: 'В работе', Completed: 'Выполнена', Cancelled: 'Отменена' }

function formatDate(value: string) {
  return new Intl.DateTimeFormat('ru-RU', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(value))
}

export function PublicDashboard({ onLogin }: { onLogin: () => void }) {
  const { session } = useAuth()
  const [requests, setRequests] = useState<ServiceRequest[]>([])
  const [loading, setLoading] = useState(true)
  const [refreshing, setRefreshing] = useState(false)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [form, setForm] = useState({ clientName: '', vehicle: '', problemDescription: '', isUrgent: false })

  async function loadRequests(isRefresh = false) {
    setError('')
    if (isRefresh) setRefreshing(true); else setLoading(true)
    try { setRequests(await api.getServiceRequests()) }
    catch (caught) { setError(caught instanceof Error ? caught.message : 'Не удалось загрузить заявки.') }
    finally { setLoading(false); setRefreshing(false) }
  }

  useEffect(() => { void loadRequests() }, [])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setFormError('')
    setSubmitting(true)
    try {
      await api.createServiceRequest({ ...form, requestedAt: null })
      setForm({ clientName: '', vehicle: '', problemDescription: '', isUrgent: false })
      await loadRequests(true)
    } catch (caught) {
      setFormError(caught instanceof ApiError ? caught.message : 'Не удалось отправить заявку. Попробуйте ещё раз.')
    } finally { setSubmitting(false) }
  }

  const stats = useMemo(() => ({ total: requests.length, urgent: requests.filter((request) => request.isUrgent).length, active: requests.filter((request) => request.status === 'New' || request.status === 'InProgress').length }), [requests])

  return <>
    <PageHeader eyebrow="Сервисный центр" title="Заявки без лишних формальностей" description="Собирайте обращения клиентов в одной очереди." action={<ApiStatusPill />} />
    <div className="stat-grid">
      <div className="stat-card"><span className="stat-icon blue">↗</span><div><small>Все заявки</small><strong>{stats.total}</strong></div></div>
      <div className="stat-card"><span className="stat-icon amber">!</span><div><small>Срочные</small><strong>{stats.urgent}</strong></div></div>
      <div className="stat-card"><span className="stat-icon navy">◷</span><div><small>Активные заявки</small><strong>{stats.active}</strong></div></div>
    </div>
    <div className="dashboard-grid">
      <section className="panel intake-panel">
        <div className="panel-heading"><div><div className="eyebrow">Приём заявок</div><h2>Создать заявку</h2></div><span className="panel-mark">＋</span></div>
        <form className="stack-form" onSubmit={handleSubmit}>
          {formError && <div className="form-alert" role="alert">{formError}</div>}
          <div className="form-grid two"><label>Ваше имя<input value={form.clientName} onChange={(event) => setForm({ ...form, clientName: event.target.value })} placeholder="Иван Иванов" required maxLength={200} /></label><label>Автомобиль<input value={form.vehicle} onChange={(event) => setForm({ ...form, vehicle: event.target.value })} placeholder="Toyota Corolla · 2018" required maxLength={200} /></label></div>
          <label>Что нужно сделать?<textarea value={form.problemDescription} onChange={(event) => setForm({ ...form, problemDescription: event.target.value })} placeholder="Опишите проблему или необходимую услугу…" rows={5} required maxLength={2000} /></label>
          <label className="checkbox-label"><input type="checkbox" checked={form.isUrgent} onChange={(event) => setForm({ ...form, isUrgent: event.target.checked })} /><span><strong>Срочная заявка</strong><small>Отметьте, если автомобиль небезопасен или требует немедленного ремонта.</small></span></label>
          <button className="button button-primary button-wide" disabled={submitting}>{submitting ? 'Отправка заявки…' : 'Отправить заявку'}</button>
        </form>
      </section>
      <section className="panel queue-panel">
        <div className="panel-heading"><div><div className="eyebrow">Очередь заявок</div><h2>Последние заявки</h2></div><button className="icon-button" onClick={() => void loadRequests(true)} disabled={refreshing} aria-label="Обновить заявки">↻</button></div>
        {loading ? <LoadingState label="Загрузка заявок…" /> : error ? <ErrorState message={error} onRetry={() => void loadRequests()} /> : requests.length === 0 ? <div className="empty-state"><span className="empty-icon">◌</span><strong>Заявок пока нет</strong><span>Здесь появятся новые заявки клиентов.</span></div> : <div className="request-list">{requests.map((request) => <RequestRow key={request.id} request={request} />)}</div>}
      </section>
    </div>
    {!session && <div className="manager-callout"><div className="callout-icon">↗</div><div><strong>Управляете сервисным центром?</strong><span>Войдите в учётную запись менеджера, чтобы управлять пользователями и создавать отчёты.</span></div><button className="button button-secondary button-small" onClick={onLogin}>Войти как менеджер</button></div>}
  </>
}

function RequestRow({ request }: { request: ServiceRequest }) {
  return <article className="request-row"><div className="request-main"><div className="request-title"><strong>{request.clientName}</strong>{request.isUrgent && <span className="badge badge-urgent">Срочно</span>}<span className={`badge badge-${request.status.toLowerCase()}`}>{statusLabels[request.status]}</span></div><p>{request.problemDescription}</p><small>{request.vehicle} · {formatDate(request.requestedAt)}</small></div><span className="request-id">#{String(request.id).padStart(4, '0')}</span></article>
}
