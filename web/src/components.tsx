import type { ButtonHTMLAttributes, InputHTMLAttributes, ReactNode, SelectHTMLAttributes } from 'react'

const buttonStyles = {
  primary: 'bg-ink px-4 text-white hover:bg-ink/85',
  secondary: 'border border-rule bg-white px-3 text-ink hover:border-ink',
  danger: 'px-2 text-pen hover:underline',
}

const fieldStyle =
  'w-full rounded-[3px] border border-rule bg-white px-3 py-2 text-ink placeholder:text-ink-soft focus:border-ink focus:shadow-[inset_0_0_0_1px_var(--color-ink)] focus:outline-none'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: keyof typeof buttonStyles
}

export function Button({ variant = 'primary', className = '', ...props }: ButtonProps) {
  return (
    <button
      className={`rounded-[3px] py-2 text-sm font-semibold focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink disabled:opacity-50 ${buttonStyles[variant]} ${className}`}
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
      <span className="mb-1 block text-sm font-semibold">{label}</span>
      {children}
    </label>
  )
}

export function ErrorMessage({ children }: { children?: ReactNode }) {
  if (!children) return null
  return (
    <p role="alert" className="border-l-2 border-pen bg-white px-3 py-2 text-sm text-pen">
      {children}
    </p>
  )
}

export function Section({ title, action, children }: { title: string; action?: ReactNode; children: ReactNode }) {
  return (
    <section>
      <div className="mb-4 flex items-end justify-between gap-4 border-b border-ink pb-2">
        <h2 className="font-serif text-[1.3125rem] font-semibold">{title}</h2>
        {action}
      </div>
      {children}
    </section>
  )
}

// Progress is drawn as a highlighter stroke on a ruled line.
export function Marker({ value, max, label, animate = false }: { value: number; max: number; label: string; animate?: boolean }) {
  const percent = max > 0 ? Math.min(100, Math.round((value / max) * 100)) : 0
  return (
    <div
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={percent}
      className="relative h-3 w-full border-b border-rule"
    >
      <div
        className={`absolute bottom-0 left-0 h-2.5 rounded-[2px] bg-marker ${animate ? 'marker-draw' : ''}`}
        style={{ width: `${percent}%` }}
      />
    </div>
  )
}

export function AuthLayout({ title, children }: { title: string; children: ReactNode }) {
  return (
    <main className="mx-auto grid min-h-screen max-w-5xl content-center gap-12 px-6 py-12 md:grid-cols-2 md:items-center">
      <div className="max-w-md">
        <p className="font-serif text-[1.3125rem] font-semibold">StudyTracker</p>
        <p className="mt-8 font-serif text-4xl leading-tight">
          Log your study time and see how close you are to your targets.
        </p>
        <div className="mt-10 max-w-xs" aria-hidden="true">
          <div className="mb-1 flex justify-between text-sm text-ink-soft">
            <span>Algorithms</span>
            <span>40 min of 1 h</span>
          </div>
          <Marker value={40} max={60} label="Example progress" animate />
        </div>
      </div>
      <div className="w-full max-w-sm md:justify-self-end">
        <h1 className="font-serif text-[1.3125rem] font-semibold">{title}</h1>
        <div className="mt-6">{children}</div>
      </div>
    </main>
  )
}
