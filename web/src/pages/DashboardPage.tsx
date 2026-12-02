import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage, send, useGet } from '../api'
import { Button, ErrorMessage, Marker, Section } from '../components'
import { formatMinutes, timeZone } from '../format'
import type { CategoryStats, PeriodStats, StudySession } from '../types'

const zone = encodeURIComponent(timeZone)

function PeriodRow({ title, period, stats }: { title: string; period: string; stats?: PeriodStats }) {
  let summary = 'Loading…'
  if (stats && stats.totalSessions === 0) summary = `No sessions yet ${period}.`
  else if (stats) {
    const sessions = stats.totalSessions === 1 ? '1 session' : `${stats.totalSessions} sessions`
    summary = `${sessions}, ${Math.round(stats.focusRate)}% of target`
  }

  return (
    <div>
      <div className="mb-2 flex items-baseline justify-between gap-4">
        <h2 className="font-serif text-[1.3125rem] font-semibold">{title}</h2>
        <p className="font-serif text-4xl tabular-nums">{stats ? formatMinutes(stats.totalFocusedMinutes) : '–'}</p>
      </div>
      <Marker value={stats?.focusRate ?? 0} max={100} label={`${title} progress`} animate />
      <p className="mt-2 text-sm text-ink-soft">{summary}</p>
    </div>
  )
}

export default function DashboardPage() {
  const today = useGet<PeriodStats>(`Study/stats/today?timeZoneId=${zone}`)
  const week = useGet<PeriodStats>(`Study/stats/week?timeZoneId=${zone}`)
  const categories = useGet<CategoryStats[]>('Study/stats/categories')
  const sessions = useGet<StudySession[]>('StudySession?page=1&pageSize=10')
  const [error, setError] = useState('')

  async function deleteSession(id: number) {
    try {
      await send('DELETE', `StudySession/${id}`)
      sessions.reload()
      today.reload()
      week.reload()
      categories.reload()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  return (
    <div className="space-y-10">
      <ErrorMessage>{error || today.error || week.error || categories.error || sessions.error}</ErrorMessage>

      <div className="grid gap-10 md:grid-cols-2">
        <PeriodRow title="Today" period="today" stats={today.data} />
        <PeriodRow title="This week" period="this week" stats={week.data} />
      </div>

      <Section title="By category">
        {categories.data?.length === 0 && (
          <p className="text-sm text-ink-soft">
            No categories yet.{' '}
            <Link to="/categories" className="font-semibold underline decoration-marker decoration-2 underline-offset-4">
              Add one
            </Link>{' '}
            to group your studies.
          </p>
        )}
        <ul className="divide-y divide-rule">
          {categories.data?.map((c) => (
            <li key={c.categoryId} className="grid gap-2 py-3 sm:grid-cols-[1fr_2fr] sm:items-center sm:gap-6">
              <div>
                <p className="font-semibold">{c.categoryName}</p>
                <p className="text-sm text-ink-soft">{c.totalStudies === 1 ? '1 study' : `${c.totalStudies} studies`}</p>
              </div>
              <div>
                <Marker value={c.totalFocusedMinutes} max={c.totalTargetMinutes} label={`${c.categoryName} progress`} />
                <p className="mt-1 text-sm text-ink-soft">
                  {formatMinutes(c.totalFocusedMinutes)} of {formatMinutes(c.totalTargetMinutes)}
                </p>
              </div>
            </li>
          ))}
        </ul>
      </Section>

      <Section title="Recent sessions">
        {sessions.data?.length === 0 && (
          <p className="text-sm text-ink-soft">
            No sessions yet. Log time on the{' '}
            <Link to="/studies" className="font-semibold underline decoration-marker decoration-2 underline-offset-4">
              Studies
            </Link>{' '}
            page.
          </p>
        )}
        <ul className="divide-y divide-rule">
          {sessions.data?.map((s) => (
            <li key={s.id} className="flex flex-wrap items-center gap-x-6 gap-y-1 py-3">
              <span className="w-40 text-sm text-ink-soft tabular-nums">
                {new Date(s.sessionDate).toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' })}
              </span>
              <span className="flex-1 font-semibold">{s.studyTitle}</span>
              <span className="tabular-nums">{formatMinutes(s.focusedMinutes)}</span>
              <Button variant="danger" onClick={() => void deleteSession(s.id)}>
                Delete
              </Button>
            </li>
          ))}
        </ul>
      </Section>
    </div>
  )
}
