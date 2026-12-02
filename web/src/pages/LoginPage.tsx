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
        className="space-y-5"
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
        <label className="flex items-center gap-3 text-base text-zinc-950">
          <input type="checkbox" className="size-4" checked={rememberMe} onChange={(e) => setRememberMe(e.target.checked)} />
          Remember me for 30 days
        </label>
        <Button type="submit" disabled={busy} className="w-full">
          Sign in
        </Button>
      </form>
      <p className="mt-8 text-base text-zinc-600">
        No account?{' '}
        <Link to="/register" className="font-semibold text-indigo-600 hover:text-indigo-500">
          Create one
        </Link>
      </p>
    </AuthLayout>
  )
}
