export interface AuthUser {
  id: number
  login: string
  name: string
  isManager: boolean
}

export interface LoginResponse {
  accessToken: string
  tokenType: string
  expiresAt: string
  user: AuthUser
}

export interface Session {
  accessToken: string
  expiresAt: string
  user: AuthUser
}

export type ServiceRequestStatus = 'New' | 'InProgress' | 'Completed' | 'Cancelled'

export interface ServiceRequest {
  id: number
  clientName: string
  problemDescription: string
  vehicle: string
  requestedAt: string
  isUrgent: boolean
  status: ServiceRequestStatus
  createdAt: string
}

export interface User {
  id: number
  login: string
  name: string
  isManager: boolean
}

export interface Report {
  id: number
  employeeName: string
  services: string
  reportDate: string
  serviceRequestId: number | null
}
