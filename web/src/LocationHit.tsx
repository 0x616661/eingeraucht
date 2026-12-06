import { ACTIVITIES } from './activities'
import { type Activity, kindLabel, type LocatedPlace, regionLabel } from './api'

/** "Du bist in …" line shared by the GPS and the manual dialog. */
export default function LocationHit({ location, prefix }: { location: LocatedPlace; prefix: string }) {
  return (
    <p className="city-hit">
      {prefix} <strong>{location.name}</strong>
      <span className={`badge kind-${location.kind.toLowerCase()}`}>{kindLabel(location)}</span>
      <br />
      <span className="muted small">
        {regionLabel(location)}
        {location.distanceKm !== null && ` · nächster Ort, ca. ${location.distanceKm.toLocaleString('de-DE')} km entfernt`}
      </span>
    </p>
  )
}

/** "Schon 2× eingeraucht" hint; a location can be visited any number of times. */
export function AlreadySmoked({ activity, count, adding = true }: { activity: Activity; count: number; adding?: boolean }) {
  if (count === 0) return null
  const t = ACTIVITIES[activity]
  return (
    <p className="already">
      {t.emoji} Hier hast du schon {count === 1 ? 'einmal' : `${count}×`} {t.done}.{adding && ' Ein weiterer Pin kommt dazu.'}
    </p>
  )
}
