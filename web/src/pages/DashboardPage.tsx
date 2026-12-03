import { TrashIcon } from '@heroicons/react/20/solid'
import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { errorMessage, get, send, useGet } from '../api'
import { useAuth } from '../auth'
import { ConfirmDialog, ErrorMessage, PageHeader, Panel, ProgressBar } from '../components'
import { formatMinutes, timeZone } from '../format'
import QuickLog from '../QuickLog'
import type { CategoryStats, PagedResult, PeriodStats, Study, StudySession } from '../types'

interface OverallStats {
  totalStudies: number
  completedStudies: number
  pendingStudies: number
  totalFocusedMinutes: number
  focusRate: number
}

interface Day {
  label: string
  minutes: number
}

const zone = encodeURIComponent(timeZone)

function startOfDay(date: Date) {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate())
}

// The API has no daily breakdown, so the last seven days are summed from the session list.
async function loadLastSevenDays(): Promise<Day[]> {
  const today = startOfDay(new Date())
  const since = new Date(today)
  since.setDate(since.getDate() - 6)

  const sessions: StudySession[] = []
  for (let page = 1; page <= 20; page++) {
    const batch = await get<StudySession[]>(`StudySession?page=${page}&pageSize=100`)
    sessions.push(...batch)
    if (batch.length < 100 || new Date(batch[batch.length - 1].sessionDate) < since) break
  }

  return Array.from({ length: 7 }, (_, i) => {
    const day = new Date(since)
    day.setDate(since.getDate() + i)
    const minutes = sessions
      .filter((s) => startOfDay(new Date(s.sessionDate)).getTime() === day.getTime())
      .reduce((sum, s) => sum + s.focusedMinutes, 0)
    return { label: day.toLocaleDateString('en-GB', { weekday: 'short' }), minutes }
  })
}

function StatCard({ label, value, detail }: { label: string; value: string; detail: string }) {
  return (
    <div className="rounded-xl bg-white p-6 shadow-sm ring-1 ring-zinc-950/5">
      <p className="text-base font-medium text-zinc-500">{label}</p>
      <p className="mt-2 text-3xl font-semibold tracking-tight text-zinc-950">{value}</p>
      <p className="mt-1 text-sm text-zinc-500">{detail}</p>
    </div>
  )
}

function WeekChart({ days }: { days?: Day[] }) {
  const max = Math.max(60, ...(days ?? []).map((d) => d.minutes))
  const total = (days ?? []).reduce((sum, d) => sum + d.minutes, 0)

  return (
    <Panel
      title="Last 7 days"
      actions={<span className="text-base text-zinc-500">{formatMinutes(total)} in total</span>}
      className="flex h-full flex-col"
    >
      <div className="flex min-h-56 flex-1 items-end gap-3" role="img" aria-label={`Focused minutes per day, ${formatMinutes(total)} in total`}>
        {(days ?? Array.from({ length: 7 }, () => ({ label: '', minutes: 0 }))).map((d, i) => (
          <div key={i} className="flex h-full flex-1 flex-col items-center justify-end gap-2">
            <span className="hidden text-sm font-medium whitespace-nowrap text-zinc-700 sm:block">
              {d.minutes > 0 ? formatMinutes(d.minutes) : ''}
            </span>
            <div className="flex w-full flex-1 items-end rounded-md bg-zinc-50">
              <div
                className="w-full rounded-md bg-indigo-500"
                style={{ height: `${(d.minutes / max) * 100}%`, minHeight: d.minutes > 0 ? 4 : 0 }}
              />
            </div>
            <span className="text-sm text-zinc-500">{d.label}</span>
          </div>
        ))}
      </div>
    </Panel>
  )
}

export default function DashboardPage() {
  const { user } = useAuth()
  const today = useGet<PeriodStats>(`Study/stats/today?timeZoneId=${zone}`)
  const week = useGet<PeriodStats>(`Study/stats/week?timeZoneId=${zone}`)
  const overall = useGet<OverallStats>('Study/stats')
  const categories = useGet<CategoryStats[]>('Study/stats/categories')
  const sessions = useGet<StudySession[]>('StudySession?page=1&pageSize=8')
  const studies = useGet<PagedResult<Study>>('Study?pageSize=50&isCompleted=false')
  const [days, setDays] = useState<Day[]>()
  const [version, setVersion] = useState(0)
  const [error, setError] = useState('')
  const [deleting, setDeleting] = useState<StudySession | null>(null)

  useEffect(() => {
    let ignore = false
    loadLastSevenDays()
      .then((result) => {
        if (!ignore) setDays(result)
      })
      .catch((e: unknown) => {
        if (!ignore) setError(errorMessage(e))
      })
    return () => {
      ignore = true
    }
  }, [version])

  function refresh() {
    today.reload()
    week.reload()
    overall.reload()
    categories.reload()
    sessions.reload()
    studies.reload()
    setVersion((v) => v + 1)
  }

  async function deleteSession(id: number) {
    try {
      await send('DELETE', `StudySession/${id}`)
      refresh()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const sessionCount = (stats?: PeriodStats) =>
    stats ? `${stats.totalSessions} ${stats.totalSessions === 1 ? 'session' : 'sessions'}` : ''

  return (
    <div className="space-y-8">
      <PageHeader title="Dashboard" description={`Welcome back, ${user?.firstName}. Here is how your studying is going.`} />

      <ErrorMessage>
        {error || today.error || week.error || overall.error || categories.error || sessions.error || studies.error}
      </ErrorMessage>

      <div className="grid gap-6 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="Today" value={today.data ? formatMinutes(today.data.totalFocusedMinutes) : '–'} detail={sessionCount(today.data)} />
        <StatCard label="This week" value={week.data ? formatMinutes(week.data.totalFocusedMinutes) : '–'} detail={sessionCount(week.data)} />
        <StatCard
          label="Studies"
          value={overall.data ? String(overall.data.totalStudies) : '–'}
          detail={overall.data ? `${overall.data.completedStudies} completed, ${overall.data.pendingStudies} in progress` : ''}
        />
        <StatCard
          label="Target progress"
          value={overall.data ? `${Math.round(overall.data.focusRate)}%` : '–'}
          detail="of all study targets"
        />
      </div>

      <div className="grid gap-6 lg:grid-cols-3">
        <div className="lg:col-span-2">
          <WeekChart days={days} />
        </div>
        {studies.data && <QuickLog studies={studies.data.items} onLogged={refresh} />}
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Panel title="By category">
          {categories.data?.length === 0 && <p className="text-base text-zinc-500">No categories yet.</p>}
          <ul className="space-y-5">
            {categories.data?.map((c) => (
              <li key={c.categoryId}>
                <div className="mb-2 flex items-baseline justify-between gap-4">
                  <span className="text-base font-medium text-zinc-950">{c.categoryName}</span>
                  <span className="text-sm text-zinc-500">
                    {formatMinutes(c.totalFocusedMinutes)} of {formatMinutes(c.totalTargetMinutes)}
                  </span>
                </div>
                <ProgressBar value={c.totalFocusedMinutes} max={c.totalTargetMinutes} label={`${c.categoryName} progress`} />
              </li>
            ))}
          </ul>
        </Panel>

        <Panel
          title="Recent sessions"
          actions={
            <Link to="/deleted" className="text-base font-medium text-indigo-600 hover:text-indigo-500">
              Deleted sessions
            </Link>
          }
        >
          {sessions.data?.length === 0 && <p className="text-base text-zinc-500">No sessions logged yet.</p>}
          <ul className="divide-y divide-zinc-950/5">
            {sessions.data?.map((s) => (
              <li key={s.id} className="flex items-center gap-4 py-3 first:pt-0 last:pb-0">
                <div className="min-w-0 flex-1">
                  <p className="truncate text-base font-medium text-zinc-950">{s.studyTitle}</p>
                  <p className="text-sm text-zinc-500">
                    {new Date(s.sessionDate).toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' })}
                  </p>
                </div>
                <span className="text-base font-medium text-zinc-950 tabular-nums">{formatMinutes(s.focusedMinutes)}</span>
                <button
                  type="button"
                  onClick={() => setDeleting(s)}
                  className="rounded-md p-1.5 text-zinc-400 hover:bg-red-50 hover:text-red-600"
                  aria-label={`Delete session for ${s.studyTitle}`}
                >
                  <TrashIcon className="size-5" />
                </button>
              </li>
            ))}
          </ul>
        </Panel>
      </div>

      {deleting && (
        <ConfirmDialog
          title="Delete this session?"
          confirmLabel="Delete session"
          onClose={() => setDeleting(null)}
          onConfirm={() => {
            setDeleting(null)
            void deleteSession(deleting.id)
          }}
        >
          {formatMinutes(deleting.focusedMinutes)} of {deleting.studyTitle} will move to deleted sessions. You can restore
          it from there.
        </ConfirmDialog>
      )}
    </div>
  )
}
