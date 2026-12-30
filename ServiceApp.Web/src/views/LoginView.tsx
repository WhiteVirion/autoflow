import { useEffect, useState } from 'react'
import { ApiError, api } from '../api/client'
import { useAuth } from '../auth/AuthContext'

interface LoginViewProps { onBack: () => void; onSuccess: () => void }

export function LoginView({ onBack, onSuccess }: LoginViewProps) {
  const { login } = useAuth()
  const [credentials, setCredentials] = useState({ login: '', password: '' })
  const [error, setError] = useState('')
  const [submitting, setSubmitting] = useState(false)

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')
    setSubmitting(true)
    try {
      await login(credentials.login, credentials.password)
      onSuccess()
    } catch (caught) {
      setError(caught instanceof ApiError && caught.status === 401 ? 'Неверный логин или пароль.' : caught instanceof Error ? caught.message : 'Сейчас не удалось войти.')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="login-page">
      <div className="login-card">
        <button className="back-link" onClick={onBack}>← Вернуться к заявкам</button>
        <div className="login-emblem">S</div>
        <div className="eyebrow">Рабочая область менеджера</div>
        <h1>Вход в систему</h1>
        <p className="muted">Войдите в учётную запись менеджера ServiceApp, чтобы просматривать сотрудников и отчёты.</p>
        <form onSubmit={handleSubmit} className="stack-form">
          {error && <div className="form-alert" role="alert">{error}</div>}
          <label>Логин<input autoFocus value={credentials.login} onChange={(event) => setCredentials({ ...credentials, login: event.target.value })} required /></label>
          <label>Пароль<input type="password" value={credentials.password} onChange={(event) => setCredentials({ ...credentials, password: event.target.value })} required /></label>
          <button className="button button-primary button-wide" disabled={submitting}>{submitting ? 'Вход…' : 'Войти'}</button>
        </form>
        <div className="login-hint"><span className="info-icon">i</span><span>При первом запуске учётная запись менеджера отсутствует. Создайте её перед входом.</span></div>
      </div>
    </div>
  )
}

export function ApiStatusPill() {
  const [status, setStatus] = useState<'checking' | 'online' | 'offline'>('checking')
  useEffect(() => {
    api.getStatus().then(() => setStatus('online')).catch(() => setStatus('offline'))
  }, [])
  return <span className={`api-pill ${status}`}><span className="status-dot" /> API {status === 'checking' ? 'проверка' : status === 'online' ? 'доступен' : 'недоступен'}</span>
}
