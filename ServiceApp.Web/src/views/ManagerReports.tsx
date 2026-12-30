import { useEffect, useState, type FormEvent } from 'react'
import { ApiError, api } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { ErrorState, LoadingState, PageHeader } from '../components/AppShell'
import type { Report } from '../types'

function formatDate(value: string) { return new Intl.DateTimeFormat('ru-RU', { dateStyle: 'medium' }).format(new Date(value)) }

export function ManagerReports() {
  const { session, handleUnauthorized } = useAuth()
  const [reports, setReports] = useState<Report[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [formError, setFormError] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [form, setForm] = useState({ employeeName: '', services: '', reportDate: '', serviceRequestId: '' })

  async function loadReports() {
    if (!session) return
    setLoading(true); setError('')
    try { setReports(await api.getReports(session.accessToken)) }
    catch (caught) { if (caught instanceof ApiError && caught.status === 401) handleUnauthorized(); else setError(caught instanceof Error ? caught.message : 'Не удалось загрузить отчёты.') }
    finally { setLoading(false) }
  }
  useEffect(() => { void loadReports() }, [session])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!session) return
    setSubmitting(true); setFormError('')
    try { await api.createReport(session.accessToken, { employeeName: form.employeeName, services: form.services, reportDate: form.reportDate ? new Date(form.reportDate).toISOString() : null, serviceRequestId: form.serviceRequestId ? Number(form.serviceRequestId) : null }); setForm({ employeeName: '', services: '', reportDate: '', serviceRequestId: '' }); await loadReports() }
    catch (caught) { if (caught instanceof ApiError && caught.status === 401) handleUnauthorized(); else setFormError(caught instanceof Error ? caught.message : 'Не удалось создать отчёт.') }
    finally { setSubmitting(false) }
  }

  return <>
    <PageHeader eyebrow="Рабочая область менеджера" title="Отчёты о работе" description="Записывайте выполненные работы и просматривайте историю обслуживания." />
    <div className="manager-grid"><section className="panel compact-panel"><div className="panel-heading"><div><div className="eyebrow">Новый отчёт</div><h2>Записать выполненные работы</h2></div></div><form className="stack-form" onSubmit={handleSubmit}>{formError && <div className="form-alert">{formError}</div>}<label>Имя сотрудника<input value={form.employeeName} onChange={(event) => setForm({ ...form, employeeName: event.target.value })} placeholder="Иван Петров" required /></label><label>Выполненные работы<textarea value={form.services} onChange={(event) => setForm({ ...form, services: event.target.value })} placeholder="Замена масла, проверка тормозов…" rows={4} required /></label><div className="form-grid two"><label>Дата отчёта<input type="datetime-local" value={form.reportDate} onChange={(event) => setForm({ ...form, reportDate: event.target.value })} /></label><label>Номер заявки <span className="label-hint">необязательно</span><input type="number" min="1" value={form.serviceRequestId} onChange={(event) => setForm({ ...form, serviceRequestId: event.target.value })} placeholder="Например, 104" /></label></div><button className="button button-primary button-wide" disabled={submitting}>{submitting ? 'Сохранение…' : 'Сохранить отчёт'}</button></form></section><section className="panel"><div className="panel-heading"><div><div className="eyebrow">История</div><h2>Последние отчёты</h2></div><span className="count-pill">{reports.length}</span></div>{loading ? <LoadingState label="Загрузка отчётов…" /> : error ? <ErrorState message={error} onRetry={() => void loadReports()} /> : reports.length === 0 ? <div className="empty-state"><span className="empty-icon">▤</span><strong>Отчётов пока нет</strong><span>Здесь появятся сохранённые отчёты.</span></div> : <div className="report-list">{reports.map((report) => <article className="report-row" key={report.id}><div className="report-avatar">{report.employeeName.slice(0, 1).toUpperCase()}</div><div><strong>{report.employeeName}</strong><p>{report.services}</p><small>{formatDate(report.reportDate)}{report.serviceRequestId ? ` · Заявка №${report.serviceRequestId}` : ''}</small></div><span className="request-id">#{String(report.id).padStart(4, '0')}</span></article>)}</div>}</section></div>
  </>
}
