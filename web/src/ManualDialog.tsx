import { type ReactNode, useEffect, useMemo, useState } from 'react'
import { ACTIVITIES, ACTIVITY_LIST } from './activities'
import { type Activity, api, type LocateResponse, type SmokedItem, type UserRef } from './api'
import { formatCoords, looksSwapped, parseCoordinates } from './coords'
import LocationHit, { AlreadySmoked } from './LocationHit'
import Modal from './Modal'
import PinForm from './PinForm'

const LOOKUP_DEBOUNCE_MS = 400

interface Props {
  /** Existing manual entry to edit; creates a new one when absent. */
  item?: SmokedItem
  /** Activity of a new entry; editing keeps the item's own. */
  activity: Activity
  /** Lets the user switch the activity of a new entry (combined map). */
  chooseActivity?: boolean
  users: UserRef[]
  onClose: () => void
  onSaved: (item: SmokedItem) => void
}

/** Manual entry: only possible by entering GPS coordinates; the server resolves the location. */
export default function ManualDialog({ item, activity: initialActivity, chooseActivity, users, onClose, onSaved }: Props) {
  const [activity, setActivity] = useState<Activity>(item?.activity ?? initialActivity)
  const t = ACTIVITIES[activity]
  const [text, setText] = useState(item ? formatCoords(item.lat, item.lon) : '')
  const coords = useMemo(() => parseCoordinates(text), [text])
  const key = coords ? formatCoords(coords.lat, coords.lon) : null
  // The visit count depends on the activity, so it is part of the lookup key.
  const lookupKey = key && `${activity}:${key}`
  const [lookup, setLookup] = useState<{ key: string; result?: LocateResponse; error?: string } | null>(null)

  useEffect(() => {
    if (!coords || !lookupKey) return
    let cancelled = false
    const timer = window.setTimeout(async () => {
      try {
        const result = await api.locate(coords.lat, coords.lon, activity)
        if (!cancelled) setLookup({ key: lookupKey, result })
      } catch (err) {
        if (!cancelled) setLookup({ key: lookupKey, error: err instanceof Error ? err.message : 'Fehler beim Bestimmen der Stadt.' })
      }
    }, LOOKUP_DEBOUNCE_MS)
    return () => {
      cancelled = true
      window.clearTimeout(timer)
    }
  }, [coords, lookupKey, activity])

  const current = lookup && lookup.key === lookupKey ? lookup : null
  const location = current?.result?.location ?? null
  // When editing, the pin itself must not count as an earlier visit.
  const earlierVisits = Math.max(0, (current?.result?.smokedCount ?? 0) - (item && location?.id === item.locationId ? 1 : 0))
  // Keep the stored full-precision position when the field was not touched.
  const position = item && text === formatCoords(item.lat, item.lon) ? { lat: item.lat, lon: item.lon } : coords
  const ready = coords !== null && location !== null

  let status: ReactNode
  if (!text.trim()) status = <span className="muted">Breitengrad zuerst, z. B. <code>49.41094, 8.70607</code></span>
  else if (!coords) status = <span className="error">Format nicht erkannt. Beispiel: 49.41094, 8.70607 oder 49°24'39.4"N 8°42'21.9"E</span>
  else if (!current) status = <span className="muted"><span className="spinner small" /> Suche Ort…</span>
  else if (current.error) status = <span className="error">{current.error}</span>
  else if (!location)
    status = (
      <span className="error">
        Im Umkreis von 30 km wurde kein Ort gefunden.
        {looksSwapped(coords) && ' Breiten- und Längengrad vertauscht?'}
      </span>
    )
  else status = (
    <>
      <LocationHit location={location} prefix="📍" />
      <AlreadySmoked activity={activity} count={earlierVisits} adding={!item} />
    </>
  )

  return (
    <Modal title={item ? `${item.name} bearbeiten` : 'Manuell eintragen'} onClose={onClose} className={t.theme}>
      <div className="pin-form">
        {chooseActivity && !item && (
          <div className="segmented" role="group" aria-label="Was machst du?">
            {ACTIVITY_LIST.map(a => (
              <button key={a} type="button" className={a === activity ? `active ${ACTIVITIES[a].theme}` : ''} aria-pressed={a === activity} onClick={() => setActivity(a)}>
                {ACTIVITIES[a].emoji} {ACTIVITIES[a].tab}
              </button>
            ))}
          </div>
        )}
        <label>
          GPS-Koordinaten
          <input
            value={text}
            onChange={e => setText(e.target.value)}
            placeholder="49.41094, 8.70607"
            inputMode="text"
            autoComplete="off"
            spellCheck={false}
            autoFocus
          />
        </label>
        <div className="coord-status">{status}</div>
        {!item && <p className="muted small">Tipp: In Google Maps oder OpenStreetMap per Rechtsklick auf den Ort die Koordinaten kopieren.</p>}
        <PinForm
          initialDate={item?.smokedOn}
          initialNote={item?.note ?? ''}
          users={users}
          initialParticipantIds={item?.participants.map(p => p.id)}
          submitLabel={item ? 'Speichern' : t.submit}
          participantsLabel={t.participants}
          disabled={!ready}
          onCancel={onClose}
          onSubmit={async (smokedOn, note, participantIds) =>
            onSaved(
              item
                ? await api.updateSmoked(item.id, smokedOn, note, participantIds, position!)
                : await api.createSmoked(activity, coords!.lat, coords!.lon, smokedOn, note, 'Manual', participantIds),
            )
          }
        />
      </div>
    </Modal>
  )
}
