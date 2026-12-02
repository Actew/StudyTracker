import { useState } from 'react'
import { Link, Navigate } from 'react-router'
import { errorMessage } from '../api'
import { useAuth, type RegisterInput } from '../auth'
import { AuthLayout, Button, ErrorMessage, Field, Input } from '../components'

const empty: RegisterInput = { firstName: '', lastName: '', email: '', password: '', confirmPassword: '' }

export default function RegisterPage() {
  const { user, register } = useAuth()
  const [form, setForm] = useState(empty)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  if (user) return <Navigate to="/" replace />

  function update(field: keyof RegisterInput, value: string) {
    setForm((current) => ({ ...current, [field]: value }))
  }

  async function submit() {
    if (form.password !== form.confirmPassword) {
      setError('Passwords do not match.')
      return
    }
    setBusy(true)
    setError('')
    try {
      await register(form)
    } catch (e) {
      setError(errorMessage(e))
      setBusy(false)
    }
  }

  return (
    <AuthLayout title="Create an account">
      <form
        className="space-y-4"
        onSubmit={(e) => {
          e.preventDefault()
          void submit()
        }}
      >
        <ErrorMessage>{error}</ErrorMessage>
        <div className="grid grid-cols-2 gap-3">
          <Field label="First name">
            <Input value={form.firstName} onChange={(e) => update('firstName', e.target.value)} required />
          </Field>
          <Field label="Last name">
            <Input value={form.lastName} onChange={(e) => update('lastName', e.target.value)} required />
          </Field>
        </div>
        <Field label="Email">
          <Input
            type="email"
            value={form.email}
            onChange={(e) => update('email', e.target.value)}
            autoComplete="email"
            required
          />
        </Field>
        <Field label="Password">
          <Input
            type="password"
            value={form.password}
            onChange={(e) => update('password', e.target.value)}
            autoComplete="new-password"
            minLength={8}
            required
          />
        </Field>
        <Field label="Confirm password">
          <Input
            type="password"
            value={form.confirmPassword}
            onChange={(e) => update('confirmPassword', e.target.value)}
            autoComplete="new-password"
            minLength={8}
            required
          />
        </Field>
        <Button type="submit" disabled={busy} className="w-full">
          Create account
        </Button>
      </form>
      <p className="mt-6 text-sm text-ink-soft">
        Already have an account?{' '}
        <Link to="/login" className="font-semibold underline decoration-marker decoration-2 underline-offset-4">
          Sign in
        </Link>
      </p>
    </AuthLayout>
  )
}
