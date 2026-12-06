import { useEffect, useState } from 'react'
import { ACTIVITIES } from './activities'
import { type Activity, api, type LocateResponse, type SmokedItem, type UserRef } from './api'
import LocationHit, { AlreadySmoked } from './LocationHit'
import Modal from './Modal'
import PinForm from './PinForm'

type Step =
  | { kind: 'locating' }
  | { kind: 'error'; message: string }
  | { kind: 'located'; lat: number; lon: number; accuracy: number; result: LocateResponse }

interface Props {
  activity: Activity
  users: UserRef[]
  onClose: () => void
  onPosition: (lat: number, lon: number) => void
  onSmoked: (item: SmokedItem) => void
}

function geolocationMessage(err: GeolocationPositionError) {
  switch (err.code) {
    case err.PERMISSION_DENIED:
      return 'Standortfreigabe verweigert. Erlaube den Zugriff in den Browser-Einstellungen.'
    case err.TIMEOUT:
      return 'Standort konnte nicht rechtzeitig ermittelt werden.'
    default:
      return 'Standort nicht verfügbar.'
  }
}

export default function SmokeDialog({ activity, users, onClose, onPosition, onSmoked }: Props) {
  const t = ACTIVITIES[activity]
  const [step, setStep] = useState<Step>({ kind: 'locating' })
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    if (!window.isSecureContext || !navigator.geolocation) {
      setStep({ kind: 'error', message: 'Standortbestimmung ist nur über HTTPS möglich.' })
      return
    }
    let cancelled = false
    setStep({ kind: 'locating' })
    navigator.geolocation.getCurrentPosition(
      async pos => {
        const { latitude: lat, longitude: lon, accuracy } = pos.coords
        onPosition(lat, lon)
        try {
          const result = await api.locate(lat, lon, activity)
          if (!cancelled) setStep({ kind: 'located', lat, lon, accuracy, result })
        } catch (err) {
          if (!cancelled) setStep({ kind: 'error', message: err instanceof Error ? err.message : 'Fehler beim Bestimmen der Stadt.' })
        }
      },
      err => !cancelled && setStep({ kind: 'error', message: geolocationMessage(err) }),
      { enableHighAccuracy: true, timeout: 15000, maximumAge: 30000 },
    )
    return () => {
      cancelled = true
    }
  }, [attempt, onPosition, activity])

  const retry = (
    <div className="actions">
      <button onClick={onClose}>Schließen</button>
      <button className="primary" onClick={() => setAttempt(a => a + 1)}>Erneut versuchen</button>
    </div>
  )

  return (
    <Modal title={t.action} onClose={onClose} className={t.theme}>
      {step.kind === 'locating' && <p className="status"><span className="spinner" /> Bestimme deinen Standort…</p>}

      {step.kind === 'error' && (
        <>
          <p className="error">{step.message}</p>
          {retry}
        </>
      )}

      {step.kind === 'located' && step.result.location === null && (
        <>
          <p>Im Umkreis von 30 km wurde kein Ort gefunden.</p>
          {step.accuracy > 500 && <p className="muted">Ungenauer Standort (±{Math.round(step.accuracy)} m).</p>}
          {retry}
        </>
      )}

      {step.kind === 'located' && step.result.location !== null && (
        <>
          <LocationHit location={step.result.location} prefix="Du bist in" />
          <AlreadySmoked activity={activity} count={step.result.smokedCount} />
          {step.accuracy > 500 && <p className="muted">Achtung: Standort ungenau (±{Math.round(step.accuracy)} m).</p>}
          <PinForm
            users={users}
            submitLabel={step.result.smokedCount > 0 ? t.submitAgain : t.submit}
            participantsLabel={t.participants}
            onCancel={onClose}
            onSubmit={async (smokedOn, note, participantIds) =>
              onSmoked(await api.createSmoked(activity, step.lat, step.lon, smokedOn, note, 'Gps', participantIds))
            }
          />
        </>
      )}
    </Modal>
  )
}
