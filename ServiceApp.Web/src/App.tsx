import { useEffect, useState } from 'react'
import { AuthProvider, useAuth } from './auth/AuthContext'
import { AppShell } from './components/AppShell'
import { LoginView } from './views/LoginView'
import { ManagerReports } from './views/ManagerReports'
import { ManagerUsers } from './views/ManagerUsers'
import { PublicDashboard } from './views/PublicDashboard'

export type View = 'dashboard' | 'users' | 'reports' | 'login'

function AppContent() {
  const { session, authExpired, clearAuthExpired } = useAuth()
  const [view, setView] = useState<View>('dashboard')

  useEffect(() => {
    if (authExpired) {
      setView('login')
      clearAuthExpired()
      return
    }
    if (!session && (view === 'users' || view === 'reports')) setView('dashboard')
  }, [authExpired, clearAuthExpired, session, view])

  if (view === 'login' && !session) return <LoginView onBack={() => setView('dashboard')} onSuccess={() => setView('dashboard')} />

  function navigate(nextView: View) {
    if (nextView === 'login' || nextView === 'dashboard' || session?.user.isManager) setView(nextView)
  }

  return <AppShell activeView={view} onNavigate={navigate}>
    {view === 'users' && session?.user.isManager ? <ManagerUsers /> : view === 'reports' && session?.user.isManager ? <ManagerReports /> : <PublicDashboard onLogin={() => setView('login')} />}
  </AppShell>
}

export default function App() { return <AuthProvider><AppContent /></AuthProvider> }
