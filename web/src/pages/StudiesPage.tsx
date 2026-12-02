import { MagnifyingGlassIcon, PlusIcon } from '@heroicons/react/20/solid'
import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage, send, useGet } from '../api'
import { Badge, Button, EmptyState, ErrorMessage, Field, Input, Modal, PageHeader, Panel, ProgressBar, Select } from '../components'
import { formatMinutes } from '../format'
import type { Category, PagedResult, Study } from '../types'

type Status = 'all' | 'active' | 'completed'
type Dialog = { kind: 'new' } | { kind: 'edit'; study: Study } | { kind: 'log'; study: Study }

function StudyForm({
  study,
  categories,
  onSaved,
  onCancel,
}: {
  study?: Study
  categories: Category[]
  onSaved: () => void
  onCancel: () => void
}) {
  const [title, setTitle] = useState(study?.title ?? '')
  const [description, setDescription] = useState(study?.description ?? '')
  const [targetMinutes, setTargetMinutes] = useState(String(study?.targetMinutes ?? 60))
  const [categoryId, setCategoryId] = useState(String(study?.categoryId ?? categories[0]?.id ?? ''))
  const [isCompleted, setIsCompleted] = useState(study?.isCompleted ?? false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  if (categories.length === 0) {
    return (
      <p className="text-base text-zinc-600">
        Studies belong to a category.{' '}
        <Link to="/categories" className="font-semibold text-indigo-600 hover:text-indigo-500">
          Create a category
        </Link>{' '}
        first.
      </p>
    )
  }

  async function submit() {
    setBusy(true)
    setError('')
    const body = { title, description: description || null, targetMinutes: Number(targetMinutes), categoryId: Number(categoryId) }
    try {
      if (study) await send('PUT', `Study/${study.id}`, { ...body, isCompleted })
      else await send('POST', 'Study', body)
      onSaved()
    } catch (e) {
      setError(errorMessage(e))
      setBusy(false)
    }
  }

  return (
    <form
      className="space-y-5"
      onSubmit={(e) => {
        e.preventDefault()
        void submit()
      }}
    >
      <ErrorMessage>{error}</ErrorMessage>
      <Field label="Title">
        <Input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={100} required autoFocus />
      </Field>
      <Field label="Description">
        <Input value={description} onChange={(e) => setDescription(e.target.value)} maxLength={500} />
      </Field>
      <div className="grid gap-5 sm:grid-cols-2">
        <Field label="Category">
          <Select value={categoryId} onChange={(e) => setCategoryId(e.target.value)}>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.categoryName}
              </option>
            ))}
          </Select>
        </Field>
        <Field label="Target (minutes)">
          <Input type="number" min={1} max={1440} value={targetMinutes} onChange={(e) => setTargetMinutes(e.target.value)} required />
        </Field>
      </div>
      {study && (
        <label className="flex items-center gap-3 text-base text-zinc-950">
          <input type="checkbox" className="size-4" checked={isCompleted} onChange={(e) => setIsCompleted(e.target.checked)} />
          Mark as completed
        </label>
      )}
      <div className="flex justify-end gap-3 pt-2">
        <Button type="button" variant="secondary" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={busy}>
          {study ? 'Save changes' : 'Add study'}
        </Button>
      </div>
    </form>
  )
}

function LogTimeForm({ study, onLogged, onCancel }: { study: Study; onLogged: () => void; onCancel: () => void }) {
  const [minutes, setMinutes] = useState('25')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit() {
    setBusy(true)
    setError('')
    try {
      await send('POST', 'StudySession', { studyId: study.id, focusedMinutes: Number(minutes) })
      onLogged()
    } catch (e) {
      setError(errorMessage(e))
      setBusy(false)
    }
  }

  return (
    <form
      className="space-y-5"
      onSubmit={(e) => {
        e.preventDefault()
        void submit()
      }}
    >
      <ErrorMessage>{error}</ErrorMessage>
      <p className="text-base text-zinc-600">
        {formatMinutes(study.totalFocusedMinutes)} of {formatMinutes(study.targetMinutes)} logged so far.
      </p>
      <Field label="Minutes">
        <Input type="number" min={1} max={1440} value={minutes} onChange={(e) => setMinutes(e.target.value)} required autoFocus />
      </Field>
      <div className="flex justify-end gap-3 pt-2">
        <Button type="button" variant="secondary" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={busy}>
          Log time
        </Button>
      </div>
    </form>
  )
}

function StatusBadge({ study }: { study: Study }) {
  if (study.isArchived) return <Badge color="amber">Archived</Badge>
  if (study.isCompleted) return <Badge color="green">Completed</Badge>
  return <Badge color="zinc">In progress</Badge>
}

export default function StudiesPage() {
  const [search, setSearch] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [status, setStatus] = useState<Status>('all')
  const [archived, setArchived] = useState(false)
  const [page, setPage] = useState(1)
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [error, setError] = useState('')

  const query = new URLSearchParams({ pageNumber: String(page), pageSize: '10', isArchived: String(archived) })
  if (search.trim()) query.set('search', search.trim())
  if (categoryId) query.set('categoryId', categoryId)
  if (status !== 'all') query.set('isCompleted', String(status === 'completed'))

  const studies = useGet<PagedResult<Study>>(`Study?${query}`)
  const categories = useGet<Category[]>('Category')
  const result = studies.data
  const filtered = search.trim() !== '' || categoryId !== '' || status !== 'all' || archived

  async function run(action: Promise<unknown>) {
    setError('')
    try {
      await action
      studies.reload()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  function closeAndReload() {
    setDialog(null)
    studies.reload()
  }

  const addButton = (
    <Button onClick={() => setDialog({ kind: 'new' })}>
      <PlusIcon className="size-5" />
      Add study
    </Button>
  )

  return (
    <div className="space-y-8">
      <PageHeader title="Studies" description="Plan what you study and log time against each target." actions={addButton} />

      <ErrorMessage>{error || studies.error || categories.error}</ErrorMessage>

      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-[1fr_14rem_12rem_auto] lg:items-center">
        <div className="relative sm:col-span-2 lg:col-span-1">
          <MagnifyingGlassIcon className="pointer-events-none absolute top-1/2 left-3.5 size-5 -translate-y-1/2 text-zinc-400" />
          <Input
            type="search"
            placeholder="Search studies"
            aria-label="Search studies"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value)
              setPage(1)
            }}
            className="pl-10"
          />
        </div>
        <Select
          value={categoryId}
          onChange={(e) => {
            setCategoryId(e.target.value)
            setPage(1)
          }}
          aria-label="Category"
        >
          <option value="">All categories</option>
          {categories.data?.map((c) => (
            <option key={c.id} value={c.id}>
              {c.categoryName}
            </option>
          ))}
        </Select>
        <Select
          value={status}
          onChange={(e) => {
            setStatus(e.target.value as Status)
            setPage(1)
          }}
          aria-label="Status"
        >
          <option value="all">All statuses</option>
          <option value="active">In progress</option>
          <option value="completed">Completed</option>
        </Select>
        <label className="flex items-center gap-2 text-base text-zinc-700">
          <input
            type="checkbox"
            className="size-4"
            checked={archived}
            onChange={(e) => {
              setArchived(e.target.checked)
              setPage(1)
            }}
          />
          Archived
        </label>
      </div>

      {result?.items.length === 0 &&
        (filtered ? (
          <EmptyState title="No matching studies" description="Try a different search or clear the filters." />
        ) : (
          <EmptyState title="No studies yet" description="Add your first study to start logging time." action={addButton} />
        ))}

      {!!result?.items.length && (
        <Panel>
          <div className="-mx-6 -my-6 overflow-x-auto">
            <table className="w-full text-left text-base">
              <thead className="border-b border-zinc-950/10 text-sm font-medium text-zinc-500">
                <tr>
                  <th className="px-6 py-3 font-medium">Study</th>
                  <th className="px-6 py-3 font-medium">Category</th>
                  <th className="px-6 py-3 font-medium">Status</th>
                  <th className="px-6 py-3 font-medium">Progress</th>
                  <th className="px-6 py-3">
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-zinc-950/5">
                {result.items.map((s) => (
                  <tr key={s.id} className="hover:bg-zinc-50">
                    <td className="min-w-56 px-6 py-4">
                      <p className="font-medium text-zinc-950">{s.title}</p>
                      {s.description && <p className="text-sm text-zinc-500">{s.description}</p>}
                    </td>
                    <td className="px-6 py-4 text-zinc-600">{s.categoryName}</td>
                    <td className="px-6 py-4">
                      <StatusBadge study={s} />
                    </td>
                    <td className="px-6 py-4">
                      <div className="w-48">
                        <ProgressBar value={s.totalFocusedMinutes} max={s.targetMinutes} label={`${s.title} progress`} />
                        <p className="mt-1.5 text-sm text-zinc-500">
                          {formatMinutes(s.totalFocusedMinutes)} of {formatMinutes(s.targetMinutes)}
                        </p>
                      </div>
                    </td>
                    <td className="px-6 py-4">
                      <div className="flex justify-end gap-4 text-base font-medium whitespace-nowrap">
                        {s.isArchived ? (
                          <button
                            type="button"
                            className="text-indigo-600 hover:text-indigo-500"
                            onClick={() => void run(send('POST', `Study/${s.id}/restore`))}
                          >
                            Restore
                          </button>
                        ) : (
                          <>
                            <button
                              type="button"
                              className="text-indigo-600 hover:text-indigo-500"
                              onClick={() => setDialog({ kind: 'log', study: s })}
                            >
                              Log time
                            </button>
                            <button
                              type="button"
                              className="text-zinc-600 hover:text-zinc-950"
                              onClick={() => setDialog({ kind: 'edit', study: s })}
                            >
                              Edit
                            </button>
                            <button
                              type="button"
                              className="text-zinc-600 hover:text-red-600"
                              onClick={() => void run(send('DELETE', `Study/${s.id}`))}
                            >
                              Archive
                            </button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>
      )}

      {result && result.totalCount > 0 && (
        <div className="flex items-center justify-between gap-4">
          <p className="text-base text-zinc-600">
            Showing {(result.pageNumber - 1) * result.pageSize + 1} to{' '}
            {Math.min(result.pageNumber * result.pageSize, result.totalCount)} of {result.totalCount} studies
          </p>
          <div className="flex gap-3">
            <Button variant="secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>
              Previous
            </Button>
            <Button variant="secondary" disabled={page >= result.totalPages} onClick={() => setPage(page + 1)}>
              Next
            </Button>
          </div>
        </div>
      )}

      {dialog?.kind === 'new' && categories.data && (
        <Modal title="Add study" onClose={() => setDialog(null)}>
          <StudyForm categories={categories.data} onSaved={closeAndReload} onCancel={() => setDialog(null)} />
        </Modal>
      )}
      {dialog?.kind === 'edit' && categories.data && (
        <Modal title="Edit study" onClose={() => setDialog(null)}>
          <StudyForm study={dialog.study} categories={categories.data} onSaved={closeAndReload} onCancel={() => setDialog(null)} />
        </Modal>
      )}
      {dialog?.kind === 'log' && (
        <Modal title={`Log time for ${dialog.study.title}`} onClose={() => setDialog(null)}>
          <LogTimeForm study={dialog.study} onLogged={closeAndReload} onCancel={() => setDialog(null)} />
        </Modal>
      )}
    </div>
  )
}
