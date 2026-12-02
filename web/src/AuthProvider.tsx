import { useEffect, useState, type ReactNode } from 'react'
import { authPost, refreshSession, setAccessToken, setSignedOutHandler } from './api'
import { AuthContext, type Auth } from './auth'
import type { AuthResponse, User } from './types'

export default function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    setSignedOutHandler(() => setUser(null))
    refreshSession().then((auth) => {
      setUser(auth?.user ?? null)
      setLoading(false)
    })
  }, [])

  function signIn(auth: AuthResponse) {
    setAccessToken(auth.accessToken)
    setUser(auth.user)
  }

  const value: Auth = {
    user,
    login: async (email, password, rememberMe) =>
      signIn(await authPost<AuthResponse>('login', { email, password, rememberMe })),
    register: async (input) => signIn(await authPost<AuthResponse>('register', input)),
    logout: async () => {
      await authPost('revoke')
      setAccessToken(null)
      setUser(null)
    },
  }

  if (loading) return null
  return <AuthContext value={value}>{children}</AuthContext>
}
