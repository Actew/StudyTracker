import { useState } from 'react'
import { errorMessage, send, useGet } from '../api'
import { Button, ErrorMessage, Field, Input, Section } from '../components'
import type { Category } from '../types'

function EditRow({
  category,
  onSave,
  onCancel,
}: {
  category: Category
  onSave: (name: string, description: string) => void
  onCancel: () => void
}) {
  const [name, setName] = useState(category.categoryName)
  const [description, setDescription] = useState(category.categoryDescription)

  return (
    <form
      className="flex flex-wrap items-center gap-2 py-3"
      onSubmit={(e) => {
        e.preventDefault()
        onSave(name, description)
      }}
    >
      <Input value={name} onChange={(e) => setName(e.target.value)} maxLength={50} className="sm:w-48" required />
      <Input
        value={description}
        onChange={(e) => setDescription(e.target.value)}
        maxLength={200}
        placeholder="Description"
        className="flex-1"
      />
      <Button type="submit">Save</Button>
      <Button type="button" variant="secondary" onClick={onCancel}>
        Cancel
      </Button>
    </form>
  )
}

export default function CategoriesPage() {
  const categories = useGet<Category[]>('Category')
  const [name, setName] = useState('')
  const [description, setDescription] = useState('')
  const [editingId, setEditingId] = useState<number | null>(null)
  const [error, setError] = useState('')

  async function run(action: Promise<unknown>) {
    setError('')
    try {
      await action
      categories.reload()
      return true
    } catch (e) {
      setError(errorMessage(e))
      return false
    }
  }

  async function create() {
    if (await run(send('POST', 'Category', { categoryName: name, categoryDescription: description || null }))) {
      setName('')
      setDescription('')
    }
  }

  async function save(id: number, categoryName: string, categoryDescription: string) {
    if (await run(send('PUT', `Category/${id}`, { categoryName, categoryDescription: categoryDescription || null }))) {
      setEditingId(null)
    }
  }

  return (
    <div className="space-y-10">
      <ErrorMessage>{error || categories.error}</ErrorMessage>

      <Section title="Add a category">
        <form
          className="grid gap-4 sm:grid-cols-[1fr_2fr_auto] sm:items-end"
          onSubmit={(e) => {
            e.preventDefault()
            void create()
          }}
        >
          <Field label="Name">
            <Input value={name} onChange={(e) => setName(e.target.value)} maxLength={50} required />
          </Field>
          <Field label="Description">
            <Input value={description} onChange={(e) => setDescription(e.target.value)} maxLength={200} />
          </Field>
          <Button type="submit">Add category</Button>
        </form>
      </Section>

      <Section title="Categories">
        {categories.data?.length === 0 && (
          <p className="text-sm text-ink-soft">No categories yet. Add one above to group your studies.</p>
        )}
        <ul className="divide-y divide-rule">
          {categories.data?.map((c) =>
            editingId === c.id ? (
              <li key={c.id}>
                <EditRow
                  category={c}
                  onSave={(n, d) => void save(c.id, n, d)}
                  onCancel={() => setEditingId(null)}
                />
              </li>
            ) : (
              <li key={c.id} className="flex items-center justify-between gap-4 py-3">
                <div>
                  <p className="font-semibold">{c.categoryName}</p>
                  {c.categoryDescription && <p className="text-sm text-ink-soft">{c.categoryDescription}</p>}
                </div>
                <div className="flex gap-2">
                  <Button variant="secondary" onClick={() => setEditingId(c.id)}>
                    Edit
                  </Button>
                  <Button variant="danger" onClick={() => void run(send('DELETE', `Category/${c.id}`))}>
                    Delete
                  </Button>
                </div>
              </li>
            ),
          )}
        </ul>
      </Section>
    </div>
  )
}
