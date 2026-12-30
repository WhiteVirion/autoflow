import { describe, expect, it } from 'vitest'
import { createSession, parseStoredSession, serializeSession } from './storage'
import type { LoginResponse } from '../types'

const loginResponse: LoginResponse = {
  accessToken: 'jwt-token',
  tokenType: 'Bearer',
  expiresAt: '2026-11-01T12:00:00Z',
  user: { id: 7, login: 'manager', name: 'Service Manager', isManager: true },
}

describe('auth storage', () => {
  it('creates a session containing only safe login response data', () => {
    const session = createSession(loginResponse)
    const stored = JSON.parse(serializeSession(session)) as Record<string, unknown>

    expect(session.accessToken).toBe('jwt-token')
    expect(session.user.isManager).toBe(true)
    expect(stored).toEqual({
      accessToken: 'jwt-token',
      expiresAt: '2026-11-01T12:00:00Z',
      user: loginResponse.user,
    })
    expect(stored).not.toHaveProperty('password')
  })

  it('rejects malformed or incomplete stored values', () => {
    expect(parseStoredSession('{not-json}')).toBeNull()
    expect(parseStoredSession(JSON.stringify({ accessToken: 'token' }))).toBeNull()
  })
})
