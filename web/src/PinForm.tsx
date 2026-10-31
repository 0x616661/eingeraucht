import { type FormEvent, useState } from 'react'
import { todayIso } from './api'

const NOTE_MAX = 500

interface Props {
  initialDate?: string
  initialNote?: string
  submitLabel: string
  /** Blocks submitting, e.g. while the position is not valid yet. */
  disabled?: boolean
  onSubmit: (smokedOn: string, note: string) => Promise<void>
  onCancel: () => void
}

/** Date + note form shared by "einrauchen" and "bearbeiten". */
export default function PinForm({ initialDate, initialNote, submitLabel, disabled, onSubmit, onCancel }: Props) {
  const [date, setDate] = useState(initialDate ?? todayIso())
  const [note, setNote] = useState(initialNote ?? '')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await onSubmit(date, note)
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
      {error && <p className="error">{error}</p>}
      <div className="actions">
        <button type="button" onClick={onCancel}>Abbrechen</button>
        <button type="submit" className="primary" disabled={busy || disabled}>{busy ? 'Speichern…' : submitLabel}</button>
      </div>
    </form>
  )
}
