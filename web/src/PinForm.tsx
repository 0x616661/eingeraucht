import { type FormEvent, useState } from 'react'
import { todayIso, type UserRef } from './api'

const NOTE_MAX = 500

interface Props {
  initialDate?: string
  initialNote?: string
  /** Users that can be added as participants (everyone except the current user). */
  users: UserRef[]
  initialParticipantIds?: number[]
  submitLabel: string
  /** Legend of the participant chips, e.g. "Mitraucher". */
  participantsLabel: string
  /** Blocks submitting, e.g. while the position is not valid yet. */
  disabled?: boolean
  onSubmit: (smokedOn: string, note: string, participantIds: number[]) => Promise<void>
  onCancel: () => void
}

/** Date, note and participants form shared by adding and editing pins of both activities. */
export default function PinForm({ initialDate, initialNote, users, initialParticipantIds, submitLabel, participantsLabel, disabled, onSubmit, onCancel }: Props) {
  const [date, setDate] = useState(initialDate ?? todayIso())
  const [note, setNote] = useState(initialNote ?? '')
  const [participants, setParticipants] = useState<number[]>(initialParticipantIds ?? [])
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await onSubmit(date, note, participants)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Speichern fehlgeschlagen.')
      setBusy(false)
    }
  }

  return (
    <form onSubmit={submit} className="pin-form">
      <label>
        Datum
        <input type="date" value={date} max={todayIso()} onChange={e => setDate(e.target.value)} required />
      </label>
      <label>
        Notiz <span className="muted">(optional)</span>
        <textarea value={note} maxLength={NOTE_MAX} rows={3} onChange={e => setNote(e.target.value)} placeholder="Wo, mit wem, wie war's?" />
        <span className="counter">{note.length}/{NOTE_MAX}</span>
      </label>
      {users.length > 0 && (
        <fieldset className="participants">
          <legend>{participantsLabel} <span className="muted">(optional)</span></legend>
          <div className="state-chips">
            {users.map(u => {
              const on = participants.includes(u.id)
              return (
                <button
                  key={u.id}
                  type="button"
                  className={on ? 'chip active' : 'chip'}
                  aria-pressed={on}
                  onClick={() => setParticipants(p => (on ? p.filter(id => id !== u.id) : [...p, u.id]))}
                >
                  {on ? '✓ ' : '+ '}
                  {u.username}
                </button>
              )
            })}
          </div>
        </fieldset>
      )}
      {error && <p className="error">{error}</p>}
      <div className="actions">
        <button type="button" onClick={onCancel}>Abbrechen</button>
        <button type="submit" className="primary" disabled={busy || disabled}>{busy ? 'Speichern…' : submitLabel}</button>
      </div>
    </form>
  )
}
