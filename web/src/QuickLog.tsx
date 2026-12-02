import { PauseIcon, PlayIcon } from '@heroicons/react/20/solid'
import { useEffect, useState } from 'react'
import { errorMessage, send } from './api'
import { Button, ErrorMessage, Field, Input, Panel, Select } from './components'
import type { Study } from './types'

interface TimerState {
  studyId: string
  startedAt: number | null
  elapsed: number
}

const storageKey = 'studytracker.timer'
const idle: TimerState = { studyId: '', startedAt: null, elapsed: 0 }

// Kept in localStorage so the timer survives page changes and reloads.
function loadTimer(): TimerState {
  try {
    return { ...idle, ...JSON.parse(localStorage.getItem(storageKey) ?? '{}') }
  } catch {
    return idle
  }
}

function formatClock(ms: number) {
  const total = Math.floor(ms / 1000)
  const hours = Math.floor(total / 3600)
  const minutes = Math.floor((total % 3600) / 60)
  const seconds = total % 60
  return [hours, minutes, seconds].map((n) => String(n).padStart(2, '0')).join(':')
}

export default function QuickLog({ studies, onLogged }: { studies: Study[]; onLogged: () => void }) {
  const [timer, setTimer] = useState(loadTimer)
  const [now, setNow] = useState(() => Date.now())
  const [minutes, setMinutes] = useState('25')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  // A saved study may since have been completed or archived, so fall back to the first one listed.
  const studyId = studies.some((s) => String(s.id) === timer.studyId) ? timer.studyId : String(studies[0]?.id ?? '')
  const running = timer.startedAt !== null
  const elapsed = timer.elapsed + (running ? now - timer.startedAt! : 0)

  useEffect(() => {
    localStorage.setItem(storageKey, JSON.stringify(timer))
  }, [timer])

  useEffect(() => {
    if (!running) return
    const id = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(id)
  }, [running])

  if (studies.length === 0) {
    return (
      <Panel title="Log time">
        <p className="text-base text-zinc-500">No studies in progress. Add one to log time against it here.</p>
      </Panel>
    )
  }

  function start() {
    const current = Date.now()
    setNow(current)
    setTimer({ ...timer, studyId, startedAt: current })
  }

  function pause() {
    setTimer({ ...timer, studyId, startedAt: null, elapsed })
  }

  async function log(focusedMinutes: number, resetTimer: boolean) {
    setBusy(true)
    setError('')
    try {
      await send('POST', 'StudySession', { studyId: Number(studyId), focusedMinutes })
      if (resetTimer) setTimer({ ...idle, studyId })
      onLogged()
    } catch (e) {
      setError(errorMessage(e))
    } finally {
      setBusy(false)
    }
  }

  const timedMinutes = Math.min(1440, Math.round(elapsed / 60000))

  return (
    <Panel title="Log time">
      <div className="space-y-5">
        <ErrorMessage>{error}</ErrorMessage>
        <Field label="Study">
          <Select
            value={studyId}
            onChange={(e) => setTimer({ ...timer, studyId: e.target.value })}
            disabled={running || elapsed > 0}
          >
            {studies.map((s) => (
              <option key={s.id} value={s.id}>
                {s.title}
              </option>
            ))}
          </Select>
        </Field>

        <div className="rounded-xl bg-zinc-50 p-5 text-center ring-1 ring-zinc-950/5">
          <p className="font-mono text-4xl font-semibold tracking-tight text-zinc-950 tabular-nums">
            {formatClock(elapsed)}
          </p>
          <div className="mt-4 flex justify-center gap-2">
            {running ? (
              <Button variant="secondary" onClick={pause}>
                <PauseIcon className="size-5" />
                Pause
              </Button>
            ) : (
              <Button variant="secondary" onClick={start}>
                <PlayIcon className="size-5" />
                {elapsed > 0 ? 'Resume' : 'Start'}
              </Button>
            )}
            <Button
              disabled={busy || timedMinutes < 1}
              onClick={() => void log(timedMinutes, true)}
              title={timedMinutes < 1 ? 'Sessions must be at least one minute long' : undefined}
            >
              Save {timedMinutes > 0 ? `${timedMinutes} min` : ''}
            </Button>
          </div>
          {elapsed > 0 && !running && (
            <button
              type="button"
              onClick={() => setTimer({ ...idle, studyId })}
              className="mt-3 text-sm font-medium text-zinc-500 hover:text-zinc-950"
            >
              Discard timer
            </button>
          )}
        </div>

        <form
          className="flex items-end gap-2"
          onSubmit={(e) => {
            e.preventDefault()
            void log(Number(minutes), false)
          }}
        >
          <Field label="Or enter minutes">
            <Input type="number" min={1} max={1440} value={minutes} onChange={(e) => setMinutes(e.target.value)} required />
          </Field>
          <Button type="submit" disabled={busy}>
            Log
          </Button>
        </form>
      </div>
    </Panel>
  )
}
