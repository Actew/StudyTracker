import { XMarkIcon } from '@heroicons/react/20/solid'
import { ClockIcon } from '@heroicons/react/24/solid'
import { useEffect, useId, type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes } from 'react'

const buttonStyles = {
  primary: 'bg-indigo-600 text-white shadow-sm hover:bg-indigo-500',
  secondary: 'bg-white text-zinc-950 shadow-sm ring-1 ring-zinc-950/10 ring-inset hover:bg-zinc-50',
  danger: 'bg-white text-red-600 shadow-sm ring-1 ring-zinc-950/10 ring-inset hover:bg-red-50',
  plain: 'text-zinc-700 hover:bg-zinc-950/5 hover:text-zinc-950',
}

const fieldStyle =
  'block w-full rounded-lg border border-zinc-950/10 bg-white px-3.5 py-2.5 text-base text-zinc-950 placeholder:text-zinc-500 focus:border-indigo-500 focus:ring-2 focus:ring-indigo-500/20 focus:outline-none disabled:bg-zinc-50'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: keyof typeof buttonStyles
}

export function Button({ variant = 'primary', className = '', ...props }: ButtonProps) {
  return (
    <button
      className={`inline-flex items-center justify-center gap-2 rounded-lg px-3.5 py-2 text-base font-semibold focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-indigo-600 disabled:opacity-50 ${buttonStyles[variant]} ${className}`}
      {...props}
    />
  )
}

export function Input({ className = '', ...props }: InputHTMLAttributes<HTMLInputElement>) {
  return <input className={`${fieldStyle} ${className}`} {...props} />
}

export function Select({ className = '', ...props }: SelectHTMLAttributes<HTMLSelectElement>) {
  return <select className={`${fieldStyle} ${className}`} {...props} />
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="block">
      <span className="mb-2 block text-base font-medium text-zinc-950">{label}</span>
      {children}
    </label>
  )
}

export function ErrorMessage({ children }: { children?: ReactNode }) {
  if (!children) return null
  return (
    <p role="alert" className="rounded-lg bg-red-50 px-4 py-3 text-base text-red-700 ring-1 ring-red-600/10">
      {children}
    </p>
  )
}

const badgeStyles = {
  green: 'bg-green-500/15 text-green-700',
  zinc: 'bg-zinc-600/10 text-zinc-700',
  amber: 'bg-amber-400/20 text-amber-700',
}

export function Badge({ color, children }: { color: keyof typeof badgeStyles; children: ReactNode }) {
  return (
    <span className={`inline-flex items-center rounded-md px-2 py-0.5 text-sm font-medium whitespace-nowrap ${badgeStyles[color]}`}>
      {children}
    </span>
  )
}

export function PageHeader({ title, description, actions }: { title: string; description?: string; actions?: ReactNode }) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4 border-b border-zinc-950/10 pb-6">
      <div>
        <h1 className="text-3xl font-semibold tracking-tight text-zinc-950">{title}</h1>
        {description && <p className="mt-2 text-base text-zinc-500">{description}</p>}
      </div>
      {actions}
    </div>
  )
}

export function Panel({
  title,
  actions,
  className = '',
  children,
}: {
  title?: string
  actions?: ReactNode
  className?: string
  children: ReactNode
}) {
  return (
    <section className={`rounded-xl bg-white p-6 shadow-sm ring-1 ring-zinc-950/5 ${className}`}>
      {(title || actions) && (
        <div className="mb-5 flex items-center justify-between gap-4">
          {title && <h2 className="text-lg font-semibold text-zinc-950">{title}</h2>}
          {actions}
        </div>
      )}
      {children}
    </section>
  )
}

export function ProgressBar({ value, max, label }: { value: number; max: number; label: string }) {
  const percent = max > 0 ? Math.min(100, Math.round((value / max) * 100)) : 0
  return (
    <div
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={percent}
      className="h-2 w-full overflow-hidden rounded-full bg-zinc-100"
    >
      <div className="h-full rounded-full bg-indigo-500" style={{ width: `${percent}%` }} />
    </div>
  )
}

export function EmptyState({ title, description, action }: { title: string; description: string; action?: ReactNode }) {
  return (
    <div className="rounded-xl border-2 border-dashed border-zinc-950/10 px-6 py-12 text-center">
      <p className="text-lg font-semibold text-zinc-950">{title}</p>
      <p className="mt-1 text-base text-zinc-500">{description}</p>
      {action && <div className="mt-6">{action}</div>}
    </div>
  )
}

export function Modal({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  const titleId = useId()

  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') onClose()
    }
    document.addEventListener('keydown', onKeyDown)
    return () => document.removeEventListener('keydown', onKeyDown)
  }, [onClose])

  return (
    <div className="fixed inset-0 z-50 flex items-start justify-center overflow-y-auto bg-zinc-950/25 p-4 pt-[10vh]">
      <div className="fixed inset-0" onClick={onClose} aria-hidden="true" />
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby={titleId}
        className="relative w-full max-w-lg rounded-2xl bg-white p-8 shadow-lg ring-1 ring-zinc-950/10"
      >
        <div className="mb-6 flex items-start justify-between gap-4">
          <h2 id={titleId} className="text-xl font-semibold text-zinc-950">
            {title}
          </h2>
          <button
            type="button"
            onClick={onClose}
            className="-m-1 rounded-md p-1 text-zinc-500 hover:bg-zinc-950/5 hover:text-zinc-950"
            aria-label="Close"
          >
            <XMarkIcon className="size-5" />
          </button>
        </div>
        {children}
      </div>
    </div>
  )
}

// For lists without a total count: Next is offered while a page comes back full.
export function Pager({ page, hasNext, onChange }: { page: number; hasNext: boolean; onChange: (page: number) => void }) {
  if (page === 1 && !hasNext) return null
  return (
    <div className="flex items-center justify-between gap-4">
      <p className="text-base text-zinc-600">Page {page}</p>
      <div className="flex gap-3">
        <Button variant="secondary" disabled={page <= 1} onClick={() => onChange(page - 1)}>
          Previous
        </Button>
        <Button variant="secondary" disabled={!hasNext} onClick={() => onChange(page + 1)}>
          Next
        </Button>
      </div>
    </div>
  )
}

export function ConfirmDialog({
  title,
  confirmLabel,
  onConfirm,
  onClose,
  children,
}: {
  title: string
  confirmLabel: string
  onConfirm: () => void
  onClose: () => void
  children: ReactNode
}) {
  return (
    <Modal title={title} onClose={onClose}>
      <p className="text-base text-zinc-600">{children}</p>
      <div className="mt-8 flex justify-end gap-3">
        <Button variant="secondary" onClick={onClose} autoFocus>
          Cancel
        </Button>
        <Button variant="danger" onClick={onConfirm}>
          {confirmLabel}
        </Button>
      </div>
    </Modal>
  )
}

export function Logo() {
  return (
    <span className="flex items-center gap-2.5">
      <span className="flex size-8 items-center justify-center rounded-lg bg-indigo-600">
        <ClockIcon className="size-5 text-white" />
      </span>
      <span className="text-lg font-semibold text-zinc-950">StudyTracker</span>
    </span>
  )
}

export function AuthLayout({ title, children }: { title: string; children: ReactNode }) {
  return (
    <main className="flex min-h-svh items-center justify-center p-4">
      <div className="w-full max-w-md rounded-2xl bg-white p-8 shadow-sm ring-1 ring-zinc-950/5 sm:p-10">
        <Logo />
        <h1 className="mt-8 text-2xl font-semibold text-zinc-950">{title}</h1>
        <div className="mt-6">{children}</div>
      </div>
    </main>
  )
}
