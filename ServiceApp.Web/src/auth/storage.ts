import type { LoginResponse, Session } from '../types'

export const SESSION_STORAGE_KEY = 'serviceapp.session'

export function createSession(response: LoginResponse): Session {
  return {
    accessToken: response.accessToken,
    expiresAt: response.expiresAt,
    user: response.user,
  }
}

export function serializeSession(session: Session): string {
  return JSON.stringify(session)
}

export function parseStoredSession(value: string | null): Session | null {
  if (!value) return null

  try {
    const parsed = JSON.parse(value) as Partial<Session>
    if (
      typeof parsed.accessToken !== 'string' ||
      typeof parsed.expiresAt !== 'string' ||
      !parsed.user ||
      typeof parsed.user.id !== 'number' ||
      typeof parsed.user.login !== 'string' ||
      typeof parsed.user.name !== 'string' ||
      typeof parsed.user.isManager !== 'boolean'
    ) {
      return null
    }

    return parsed as Session
  } catch {
    return null
  }
}

export function loadSession(): Session | null {
  return parseStoredSession(window.localStorage.getItem(SESSION_STORAGE_KEY))
}

export function saveSession(session: Session): void {
  window.localStorage.setItem(SESSION_STORAGE_KEY, serializeSession(session))
}

export function clearSession(): void {
  window.localStorage.removeItem(SESSION_STORAGE_KEY)
}
