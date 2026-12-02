import { useEffect, useState } from 'react'
import type { AuthResponse } from './types'

export class ApiError extends Error {
  status: number
  detail?: string
  errors: Record<string, string[]>

  constructor(status: number, message: string, detail?: string, errors: Record<string, string[]> = {}) {
    super(message)
    this.status = status
    this.detail = detail
    this.errors = errors
  }
}

let accessToken: string | null = null
let refreshing: Promise<AuthResponse | null> | null = null
let onSignedOut = () => {}

export function setAccessToken(token: string | null) {
  accessToken = token
}

export function setSignedOutHandler(handler: () => void) {
  onSignedOut = handler
}

export function errorMessage(error: unknown) {
  if (!(error instanceof ApiError)) return 'Something went wrong. Please try again.'
  return error.detail ?? Object.values(error.errors)[0]?.[0] ?? error.message
}

async function readBody<T>(response: Response): Promise<T> {
  if (!response.ok) {
    const problem = await response.json().catch(() => null)
    throw new ApiError(response.status, problem?.title ?? response.statusText, problem?.detail, problem?.errors)
  }
  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

// Auth endpoints need a fresh CSRF token; the refresh token travels in an HttpOnly cookie.
export async function authPost<T>(action: string, body?: unknown) {
  const { csrfToken } = await readBody<{ csrfToken: string }>(await fetch('/api/Auth/csrf'))
  const response = await fetch(`/api/Auth/${action}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrfToken },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  return readBody<T>(response)
}

export function refreshSession() {
  refreshing ??= authPost<AuthResponse>('refresh')
    .then((auth) => {
      accessToken = auth.accessToken
      return auth
    })
    .catch(() => {
      accessToken = null
      return null
    })
    .finally(() => {
      refreshing = null
    })
  return refreshing
}

async function request<T>(path: string, init: RequestInit, retry = true): Promise<T> {
  const headers = new Headers(init.headers)
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`)
  if (init.body) headers.set('Content-Type', 'application/json')

  const response = await fetch(`/api/${path}`, { ...init, headers })
  if (response.status === 401 && retry) {
    if (await refreshSession()) return request<T>(path, init, false)
    onSignedOut()
  }
  return readBody<T>(response)
}

export function get<T>(path: string) {
  return request<T>(path, {})
}

export function send<T = void>(method: 'POST' | 'PUT' | 'DELETE', path: string, body?: unknown) {
  return request<T>(path, { method, body: body === undefined ? undefined : JSON.stringify(body) })
}

export function useGet<T>(path: string) {
  const [data, setData] = useState<T>()
  const [error, setError] = useState('')
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let ignore = false
    get<T>(path)
      .then((result) => {
        if (ignore) return
        setData(result)
        setError('')
      })
      .catch((e: unknown) => {
        if (!ignore) setError(errorMessage(e))
      })
    return () => {
      ignore = true
    }
  }, [path, version])

  return { data, error, reload: () => setVersion((v) => v + 1) }
}
