import { useState } from 'react'
import { errorMessage, send, useGet } from '../api'
import { Button, EmptyState, ErrorMessage, PageHeader, Pager, Panel } from '../components'
import { formatMinutes } from '../format'
import type { DeletedStudySession } from '../types'

const pageSize = 50
const dateFormat: Intl.DateTimeFormatOptions = { dateStyle: 'medium', timeStyle: 'short' }

export default function DeletedPage() {
  const [page, setPage] = useState(1)
  const sessions = useGet<DeletedStudySession[]>(`StudySession/deleted?page=${page}&pageSize=${pageSize}`)
  const [error, setError] = useState('')

  async function restore(id: number) {
    setError('')
    try {
      await send('POST', `StudySession/${id}/restore`)
      sessions.reload()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  return (
    <div className="space-y-8">
      <PageHeader
        title="Deleted"
        description="Deleted sessions stay here and do not count in your totals until you restore them."
      />

      <ErrorMessage>{error || sessions.error}</ErrorMessage>

      {sessions.data?.length === 0 &&
        (page > 1 ? (
          <p className="text-base text-zinc-500">No older deleted sessions.</p>
        ) : (
          <EmptyState title="Nothing deleted" description="Sessions you delete show up here, so you can restore them." />
        ))}

      {!!sessions.data?.length && (
        <Panel>
          <ul className="divide-y divide-zinc-950/5">
            {sessions.data.map((s) => (
              <li key={s.id} className="flex items-center gap-4 py-3 first:pt-0 last:pb-0">
                <div className="min-w-0 flex-1">
                  <p className="truncate text-base font-medium text-zinc-950">{s.studyTitle}</p>
                  <p className="text-sm text-zinc-500">
                    Logged {new Date(s.sessionDate).toLocaleString('en-GB', dateFormat)}, deleted{' '}
                    {new Date(s.deletedAt).toLocaleString('en-GB', dateFormat)}
                  </p>
                </div>
                <span className="text-base font-medium text-zinc-950 tabular-nums">{formatMinutes(s.focusedMinutes)}</span>
                <Button variant="secondary" onClick={() => void restore(s.id)}>
                  Restore
                </Button>
              </li>
            ))}
          </ul>
        </Panel>
      )}

      {sessions.data && <Pager page={page} hasNext={sessions.data.length === pageSize} onChange={setPage} />}
    </div>
  )
}
