import type { ReactNode } from 'react'
import type { View } from '../App'
import { useAuth } from '../auth/AuthContext'

interface AppShellProps {
  activeView: View
  onNavigate: (view: View) => void
  children: ReactNode
}

export function AppShell({ activeView, onNavigate, children }: AppShellProps) {
  const { session, logout } = useAuth()
  const isManager = Boolean(session?.user.isManager)

  return (
    <div className="app-frame">
      <header className="topbar">
        <button className="brand" onClick={() => onNavigate('dashboard')} aria-label="Перейти к заявкам">
          <span className="brand-mark">S</span>
          <span>
            <strong>ServiceApp</strong>
            <small>станция технического обслуживания</small>
          </span>
        </button>
        <div className="topbar-actions">
          {session ? (
            <>
              <span className="user-chip">
                <span className="avatar">{session.user.name.slice(0, 1).toUpperCase()}</span>
                <span>
                  <strong>{session.user.name}</strong>
                  <small>{isManager ? 'Доступ менеджера' : 'Вы вошли в систему'}</small>
                </span>
              </span>
              <button className="button button-ghost" onClick={logout}>Выйти</button>
            </>
          ) : (
            <button className="button button-primary button-small" onClick={() => onNavigate('login')}>Вход для менеджера</button>
          )}
        </div>
      </header>

      <div className="shell-body">
        <aside className="sidebar" aria-label="Основная навигация">
          <div className="sidebar-label">Рабочая область</div>
          <button className={`nav-item ${activeView === 'dashboard' ? 'active' : ''}`} onClick={() => onNavigate('dashboard')}>
            <span className="nav-icon">⌂</span> Заявки
          </button>
          {isManager && (
            <>
              <div className="sidebar-label manager-label">Менеджер</div>
              <button className={`nav-item ${activeView === 'users' ? 'active' : ''}`} onClick={() => onNavigate('users')}>
                <span className="nav-icon">♙</span> Сотрудники
              </button>
              <button className={`nav-item ${activeView === 'reports' ? 'active' : ''}`} onClick={() => onNavigate('reports')}>
                <span className="nav-icon">▤</span> Отчёты
              </button>
            </>
          )}
          <div className="sidebar-note">
            <span className="status-dot" />
            <div><strong>Приём заявок открыт</strong><small>Клиенты могут отправить заявку без регистрации.</small></div>
          </div>
        </aside>
        <main className="main-content">{children}</main>
      </div>
    </div>
  )
}

export function PageHeader({ eyebrow, title, description, action }: { eyebrow: string; title: string; description: string; action?: ReactNode }) {
  return (
    <div className="page-header">
      <div><div className="eyebrow">{eyebrow}</div><h1>{title}</h1><p>{description}</p></div>
      {action && <div className="page-header-action">{action}</div>}
    </div>
  )
}

export function LoadingState({ label = 'Загрузка данных…' }: { label?: string }) {
  return <div className="state-card"><span className="spinner" />{label}</div>
}

export function ErrorState({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return <div className="state-card state-error"><strong>Произошла ошибка</strong><span>{message}</span>{onRetry && <button className="button button-secondary button-small" onClick={onRetry}>Повторить</button>}</div>
}
