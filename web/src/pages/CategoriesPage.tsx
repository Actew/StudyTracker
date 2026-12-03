import { PlusIcon } from '@heroicons/react/20/solid'
import { useState } from 'react'
import { errorMessage, send, useGet } from '../api'
import { Button, ConfirmDialog, EmptyState, ErrorMessage, Field, Input, Modal, PageHeader, Panel } from '../components'
import { formatMinutes } from '../format'
import type { Category, CategoryStats } from '../types'

function CategoryForm({ category, onSaved, onCancel }: { category?: Category; onSaved: () => void; onCancel: () => void }) {
  const [name, setName] = useState(category?.categoryName ?? '')
  const [description, setDescription] = useState(category?.categoryDescription ?? '')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit() {
    setBusy(true)
    setError('')
    const body = { categoryName: name, categoryDescription: description || null }
    try {
      if (category) await send('PUT', `Category/${category.id}`, body)
      else await send('POST', 'Category', body)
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
      <Field label="Name">
        <Input value={name} onChange={(e) => setName(e.target.value)} maxLength={50} required autoFocus />
      </Field>
      <Field label="Description">
        <Input value={description} onChange={(e) => setDescription(e.target.value)} maxLength={200} />
      </Field>
      <div className="flex justify-end gap-3 pt-2">
        <Button type="button" variant="secondary" onClick={onCancel}>
          Cancel
        </Button>
        <Button type="submit" disabled={busy}>
          {category ? 'Save changes' : 'Add category'}
        </Button>
      </div>
    </form>
  )
}

export default function CategoriesPage() {
  const categories = useGet<Category[]>('Category')
  const stats = useGet<CategoryStats[]>('Study/stats/categories')
  const [dialog, setDialog] = useState<{ category?: Category } | null>(null)
  const [deleting, setDeleting] = useState<Category | null>(null)
  const [error, setError] = useState('')

  function reload() {
    categories.reload()
    stats.reload()
  }

  function closeAndReload() {
    setDialog(null)
    reload()
  }

  async function remove(id: number) {
    setError('')
    try {
      await send('DELETE', `Category/${id}`)
      reload()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const addButton = (
    <Button onClick={() => setDialog({})}>
      <PlusIcon className="size-5" />
      Add category
    </Button>
  )

  return (
    <div className="space-y-8">
      <PageHeader title="Categories" description="Group your studies by subject." actions={addButton} />

      <ErrorMessage>{error || categories.error || stats.error}</ErrorMessage>

      {categories.data?.length === 0 && (
        <EmptyState title="No categories yet" description="Add a category, then create studies inside it." action={addButton} />
      )}

      {!!categories.data?.length && (
        <Panel>
          <div className="-mx-6 -my-6 overflow-x-auto">
            <table className="w-full text-left text-base">
              <thead className="border-b border-zinc-950/10 text-sm text-zinc-500">
                <tr>
                  <th className="px-6 py-3 font-medium">Name</th>
                  <th className="px-6 py-3 font-medium">Studies</th>
                  <th className="px-6 py-3 font-medium">Focused time</th>
                  <th className="px-6 py-3">
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-zinc-950/5">
                {categories.data.map((c) => {
                  const s = stats.data?.find((x) => x.categoryId === c.id)
                  return (
                    <tr key={c.id} className="hover:bg-zinc-50">
                      <td className="min-w-48 px-6 py-4">
                        <p className="font-medium text-zinc-950">{c.categoryName}</p>
                        {c.categoryDescription && <p className="text-sm text-zinc-500">{c.categoryDescription}</p>}
                      </td>
                      <td className="px-6 py-4 text-zinc-600 tabular-nums">{s?.totalStudies ?? 0}</td>
                      <td className="px-6 py-4 text-zinc-600 tabular-nums">{formatMinutes(s?.totalFocusedMinutes ?? 0)}</td>
                      <td className="px-6 py-4">
                        <div className="flex justify-end gap-4 font-medium whitespace-nowrap">
                          <button
                            type="button"
                            className="text-indigo-600 hover:text-indigo-500"
                            onClick={() => setDialog({ category: c })}
                          >
                            Edit
                          </button>
                          <button type="button" className="text-zinc-600 hover:text-red-600" onClick={() => setDeleting(c)}>
                            Delete
                          </button>
                        </div>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </Panel>
      )}

      {dialog && (
        <Modal title={dialog.category ? 'Edit category' : 'Add category'} onClose={() => setDialog(null)}>
          <CategoryForm category={dialog.category} onSaved={closeAndReload} onCancel={() => setDialog(null)} />
        </Modal>
      )}
      {deleting && (
        <ConfirmDialog
          title="Delete this category?"
          confirmLabel="Delete category"
          onClose={() => setDeleting(null)}
          onConfirm={() => {
            setDeleting(null)
            void remove(deleting.id)
          }}
        >
          {deleting.categoryName} will be deleted permanently. This cannot be undone.
        </ConfirmDialog>
      )}
    </div>
  )
}
