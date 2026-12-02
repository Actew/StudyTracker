import { useState } from 'react'
import { Link, Navigate } from 'react-router'
import { errorMessage } from '../api'
import { useAuth } from '../auth'
import { AuthLayout, Button, ErrorMessage, Field, Input } from '../components'

export default function LoginPage() {
  const { user, login } = useAuth()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [rememberMe, setRememberMe] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  if (user) return <Navigate to="/" replace />

  async function submit() {
    setBusy(true)
    setError('')
    try {
      await login(email, password, rememberMe)
    } catch (e) {
      setError(errorMessage(e))
      setBusy(false)
    }
  }

  return (
    <AuthLayout title="Sign in">
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          void submit()
        }}
      >
        <ErrorMessage>{error}</ErrorMessage>
        <Field label="Email">
          <Input type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="email" required />
        </Field>
        <Field label="Password">
          <Input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
            required
          />
        </Field>
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={rememberMe} onChange={(e) => setRememberMe(e.target.checked)} />
          Remember me for 30 days
        </label>
        <Button type="submit" disabled={busy} className="w-full">
          Sign in
        </Button>
      </form>
      <p className="mt-6 text-sm text-ink-soft">
        No account?{' '}
        <Link to="/register" className="font-semibold underline decoration-marker decoration-2 underline-offset-4">
          Create one
        </Link>
      </p>
    </AuthLayout>
  )
}
