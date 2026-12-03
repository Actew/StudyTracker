import { BookOpenIcon, ClockIcon, TagIcon } from '@heroicons/react/20/solid'
import { useState, type ReactNode } from 'react'
import { useGet } from '../api'
import { EmptyState, ErrorMessage, PageHeader, Pager, Panel } from '../components'
import { formatMinutes } from '../format'
import type { HistoryEntry } from '../types'

type Filter = '' | HistoryEntry['subject']

const filters: { value: Filter; label: string }[] = [
  { value: '', label: 'All' },
  { value: 'Category', label: 'Categories' },
  { value: 'Study', label: 'Studies' },
  { value: 'Session', label: 'Sessions' },
]

const icons = { Category: TagIcon, Study: BookOpenIcon, Session: ClockIcon }
const pageSize = 50

function describe(entry: HistoryEntry): ReactNode {
  const title = <span className="font-medium text-zinc-950">{entry.title}</span>
  if (entry.subject !== 'Session') {
    return (
      <>
        {entry.action} {entry.subject.toLowerCase()} {title}
      </>
    )
  }
  const minutes = formatMinutes(entry.minutes ?? 0)
  if (entry.action === 'Logged') {
    return (
      <>
        Logged <span className="font-medium text-zinc-950">{minutes}</span> on {title}
      </>
    )
  }
  return (
    <>
      {entry.action} a {minutes} session of {title}
    </>
  )
}

function dayLabel(date: Date) {
  const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()
  const daysAgo = Math.round((startOfDay(new Date()) - startOfDay(date)) / 86_400_000)
  if (daysAgo === 0) return 'Today'
  if (daysAgo === 1) return 'Yesterday'
  return date.toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
}

function groupByDay(entries: HistoryEntry[]) {
  const groups: { label: string; entries: HistoryEntry[] }[] = []
  for (const entry of entries) {
    const label = dayLabel(new Date(entry.createdAt))
    const last = groups.at(-1)
    if (last?.label === label) last.entries.push(entry)
    else groups.push({ label, entries: [entry] })
  }
  return groups
}

export default function HistoryPage() {
  const [filter, setFilter] = useState<Filter>('')
  const [page, setPage] = useState(1)
  const history = useGet<HistoryEntry[]>(
    `History?page=${page}&pageSize=${pageSize}${filter ? `&subject=${filter}` : ''}`,
  )
  const entries = history.data

  return (
    <div className="space-y-8">
      <PageHeader title="History" description="Everything you added, changed or deleted, newest first." />

      <div className="flex flex-wrap gap-2" role="group" aria-label="Show changes to">
        {filters.map((f) => (
          <button
            key={f.label}
            type="button"
            aria-pressed={filter === f.value}
            onClick={() => {
              setFilter(f.value)
              setPage(1)
            }}
            className={`rounded-lg px-3.5 py-2 text-base font-medium ${
              filter === f.value
                ? 'bg-zinc-950 text-white'
                : 'bg-white text-zinc-700 ring-1 ring-zinc-950/10 hover:bg-zinc-50'
            }`}
          >
            {f.label}
          </button>
        ))}
      </div>

      <ErrorMessage>{history.error}</ErrorMessage>

      {entries?.length === 0 &&
        (page > 1 ? (
          <p className="text-base text-zinc-500">No older changes.</p>
        ) : (
          <EmptyState
            title="No history yet"
            description="Changes to your categories, studies and sessions show up here."
          />
        ))}

      {entries &&
        groupByDay(entries).map((group) => (
          <Panel key={group.label} title={group.label}>
            <ul className="divide-y divide-zinc-950/5">
              {group.entries.map((entry) => {
                const Icon = icons[entry.subject]
                return (
                  <li key={entry.id} className="flex items-center gap-4 py-3 first:pt-0 last:pb-0">
                    <span
                      className={`flex size-9 shrink-0 items-center justify-center rounded-full ${
                        entry.action === 'Deleted' ? 'bg-red-50 text-red-600' : 'bg-indigo-50 text-indigo-600'
                      }`}
                    >
                      <Icon className="size-5" />
                    </span>
                    <p className="min-w-0 flex-1 text-base text-zinc-600">{describe(entry)}</p>
                    <time dateTime={entry.createdAt} className="text-sm text-zinc-500 tabular-nums">
                      {new Date(entry.createdAt).toLocaleTimeString('en-GB', { timeStyle: 'short' })}
                    </time>
                  </li>
                )
              })}
            </ul>
          </Panel>
        ))}

      {entries && <Pager page={page} hasNext={entries.length === pageSize} onChange={setPage} />}
    </div>
  )
}
