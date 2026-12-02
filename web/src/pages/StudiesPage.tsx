import { useState } from 'react'
import { Link } from 'react-router'
import { errorMessage, send, useGet } from '../api'
import { Button, ErrorMessage, Field, Input, Marker, Section, Select } from '../components'
import { formatMinutes } from '../format'
import type { Category, PagedResult, Study } from '../types'

type Status = 'all' | 'active' | 'completed'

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
      <p className="text-sm text-ink-soft">
        Studies belong to a category.{' '}
        <Link to="/categories" className="font-semibold underline decoration-marker decoration-2 underline-offset-4">
          Create a category
        </Link>{' '}
        first.
      </p>
    )
  }

  async function submit() {
    setBusy(true)
    setError('')
    const body = {
      title,
      description: description || null,
      targetMinutes: Number(targetMinutes),
      categoryId: Number(categoryId),
    }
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
      className="space-y-4"
      onSubmit={(e) => {
        e.preventDefault()
        void submit()
      }}
    >
      <ErrorMessage>{error}</ErrorMessage>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Title">
          <Input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={100} required />
        </Field>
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
          <Input
            type="number"
            min={1}
            max={1440}
            value={targetMinutes}
            onChange={(e) => setTargetMinutes(e.target.value)}
            required
          />
        </Field>
        <Field label="Description">
          <Input value={description} onChange={(e) => setDescription(e.target.value)} maxLength={500} />
        </Field>
      </div>
      {study && (
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={isCompleted} onChange={(e) => setIsCompleted(e.target.checked)} />
          Completed
        </label>
      )}
      <div className="flex justify-end gap-2">
        <Button type="button" variant="secondary" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={busy}>
          {study ? 'Save' : 'Add study'}
        </Button>
      </div>
    </form>
  )
}

function LogTime({ studyId, onLogged }: { studyId: number; onLogged: () => void }) {
  const [minutes, setMinutes] = useState('25')
  const [error, setError] = useState('')

  async function submit() {
    setError('')
    try {
      await send('POST', 'StudySession', { studyId, focusedMinutes: Number(minutes) })
      onLogged()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  return (
    <form
      className="flex items-center gap-2"
      onSubmit={(e) => {
        e.preventDefault()
        void submit()
      }}
    >
      <Input
        type="number"
        min={1}
        max={1440}
        value={minutes}
        onChange={(e) => setMinutes(e.target.value)}
        className="w-20"
        aria-label="Minutes"
        required
      />
      <Button type="submit" variant="secondary">
        Log
      </Button>
      {error && <span className="text-xs text-pen">{error}</span>}
    </form>
  )
}

function Progress({ study }: { study: Study }) {
  return (
    <div className="w-44">
      <Marker value={study.totalFocusedMinutes} max={study.targetMinutes} label={`${study.title} progress`} />
      <p className="mt-1 text-xs text-ink-soft">
        {formatMinutes(study.totalFocusedMinutes)} of {formatMinutes(study.targetMinutes)}
      </p>
    </div>
  )
}

export default function StudiesPage() {
  const [search, setSearch] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [status, setStatus] = useState<Status>('all')
  const [archived, setArchived] = useState(false)
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<Study | 'new' | null>(null)
  const [error, setError] = useState('')

  const query = new URLSearchParams({ pageNumber: String(page), pageSize: '10', isArchived: String(archived) })
  if (search.trim()) query.set('search', search.trim())
  if (categoryId) query.set('categoryId', categoryId)
  if (status !== 'all') query.set('isCompleted', String(status === 'completed'))

  const studies = useGet<PagedResult<Study>>(`Study?${query}`)
  const categories = useGet<Category[]>('Category')

  async function run(action: Promise<unknown>) {
    setError('')
    try {
      await action
      studies.reload()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const result = studies.data
  const filtered = search.trim() !== '' || categoryId !== '' || status !== 'all' || archived

  return (
    <div className="space-y-10">
      <ErrorMessage>{error || studies.error || categories.error}</ErrorMessage>

      {editing && categories.data && (
        <Section title={editing === 'new' ? 'New study' : 'Edit study'}>
          <StudyForm
            key={editing === 'new' ? 'new' : editing.id}
            study={editing === 'new' ? undefined : editing}
            categories={categories.data}
            onSaved={() => {
              setEditing(null)
              studies.reload()
            }}
            onCancel={() => setEditing(null)}
          />
        </Section>
      )}

      <Section title="Studies" action={!editing && <Button onClick={() => setEditing('new')}>Add study</Button>}>
        <div className="mb-4 grid gap-3 sm:grid-cols-4">
          <Input
            type="search"
            placeholder="Search"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value)
              setPage(1)
            }}
            className="sm:col-span-2"
          />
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
            <option value="all">All</option>
            <option value="active">In progress</option>
            <option value="completed">Completed</option>
          </Select>
        </div>
        <label className="mb-4 flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={archived}
            onChange={(e) => {
              setArchived(e.target.checked)
              setPage(1)
            }}
          />
          Show archived studies
        </label>

        {result?.items.length === 0 && (
          <p className="text-sm text-ink-soft">
            {filtered ? 'No studies match these filters.' : 'No studies yet. Add one to start logging time.'}
          </p>
        )}

        {!!result?.items.length && (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="text-sm text-ink-soft">
                <tr>
                  <th className="pb-2 font-semibold">Study</th>
                  <th className="pb-2 font-semibold">Category</th>
                  <th className="pb-2 font-semibold">Progress</th>
                  <th className="pb-2 font-semibold">{archived ? '' : 'Log time'}</th>
                  <th className="pb-2" />
                </tr>
              </thead>
              <tbody className="divide-y divide-rule">
                {result.items.map((s) => (
                  <tr key={s.id}>
                    <td className="py-3 pr-4">
                      <p className="font-semibold">
                        {s.title}
                        {s.isCompleted && (
                          <span className="ml-2 rounded-[2px] bg-marker px-1 text-xs font-semibold">Completed</span>
                        )}
                      </p>
                      {s.description && <p className="text-sm text-ink-soft">{s.description}</p>}
                    </td>
                    <td className="py-3 pr-4 text-ink-soft">{s.categoryName}</td>
                    <td className="py-3 pr-4">
                      <Progress study={s} />
                    </td>
                    <td className="py-3 pr-4">{!archived && <LogTime studyId={s.id} onLogged={studies.reload} />}</td>
                    <td className="py-3">
                      <div className="flex justify-end gap-2">
                        {archived ? (
                          <Button variant="secondary" onClick={() => void run(send('POST', `Study/${s.id}/restore`))}>
                            Restore
                          </Button>
                        ) : (
                          <>
                            <Button variant="secondary" onClick={() => setEditing(s)}>
                              Edit
                            </Button>
                            <Button variant="danger" onClick={() => void run(send('DELETE', `Study/${s.id}`))}>
                              Archive
                            </Button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {result && result.totalPages > 1 && (
          <div className="mt-4 flex items-center justify-between text-sm text-ink-soft">
            <Button variant="secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>
              Previous
            </Button>
            <span>
              Page {result.pageNumber} of {result.totalPages}
            </span>
            <Button variant="secondary" disabled={page >= result.totalPages} onClick={() => setPage(page + 1)}>
              Next
            </Button>
          </div>
        )}
      </Section>
    </div>
  )
}
