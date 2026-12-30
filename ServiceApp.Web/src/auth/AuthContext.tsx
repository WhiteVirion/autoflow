import { createContext, useContext, useMemo, useState, type PropsWithChildren } from 'react'
import { api } from '../api/client'
import { clearSession, createSession, loadSession, saveSession } from './storage'
import type { Session } from '../types'

interface AuthContextValue {
  session: Session | null
  authExpired: boolean
  login: (login: string, password: string) => Promise<void>
  logout: () => void
  handleUnauthorized: () => void
  clearAuthExpired: () => void
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined)

export function AuthProvider({ children }: PropsWithChildren) {
  const [session, setSession] = useState<Session | null>(() => loadSession())
  const [authExpired, setAuthExpired] = useState(false)

  const value = useMemo<AuthContextValue>(
    () => ({
      session,
      authExpired,
      async login(login: string, password: string) {
        const response = await api.login(login, password)
        const nextSession = createSession(response)
        saveSession(nextSession)
        setSession(nextSession)
        setAuthExpired(false)
      },
      logout() {
        clearSession()
        setSession(null)
        setAuthExpired(false)
      },
      handleUnauthorized() {
        clearSession()
        setSession(null)
        setAuthExpired(true)
      },
      clearAuthExpired() {
        setAuthExpired(false)
      },
    }),
    [authExpired, session],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used inside AuthProvider')
  return context
}
