import type { OsmElement } from './zones'

export type LocationKind = 'City' | 'Municipality' | 'Place'

export interface LocatedPlace {
  id: number
  key: string
  name: string
  bez: string
  kind: LocationKind
  countryCode: string
  region: string
  /** Set for nearest-place matches (outside German municipalities). */
  distanceKm: number | null
}

export interface LocateResponse {
  location: LocatedPlace | null
  /** How often the current user already has a pin of the requested activity here. */
  smokedCount: number
}

export type PinSource = 'Gps' | 'Manual'

/** "Hier einrauchen" or "Hier lecker Bierchen"; each has its own map, list and progress. */
export type Activity = 'Smoke' | 'Beer'

export interface UserRef {
  id: number
  username: string
}

export interface SmokedItem {
  id: number
  locationId: number
  name: string
  bez: string
  kind: LocationKind
  countryCode: string
  region: string
  lat: number
  lon: number
  source: PinSource
  activity: Activity
  smokedOn: string
  note: string | null
  createdAt: string
  owner: UserRef
  /** False when the current user was only added as participant (can leave, not edit). */
  isOwner: boolean
  participants: UserRef[]
}

export interface SmokedList {
  /** Number of German cities. */
  totalCities: number
  items: SmokedItem[]
}

/** Another user's pin (without note). */
export interface OtherPin {
  id: number
  username: string
  name: string
  bez: string
  kind: LocationKind
  countryCode: string
  region: string
  lat: number
  lon: number
  activity: Activity
  smokedOn: string
  participants: string[]
}

export interface ZonesResponse {
  elements: OsmElement[]
  /** Some tiles could not be loaded (Overpass unavailable and nothing cached). */
  incomplete: boolean
}

export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message)
  }
}

/** Called on any 401 so the app can fall back to the login screen. */
let onUnauthorized: () => void = () => {}
export function setUnauthorizedHandler(handler: () => void) {
  onUnauthorized = handler
}

async function request<T>(method: string, url: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const res = await fetch(url, {
    method,
    credentials: 'same-origin',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
    signal,
  })

  if (res.status === 401 && !url.endsWith('/auth/login')) onUnauthorized()
  if (!res.ok) {
    let message = `Fehler ${res.status}`
    try {
      const problem = await res.json()
      message = problem.detail ?? problem.title ?? message
    } catch {
      /* no problem details */
    }
    if (res.status === 429) message = 'Zu viele Versuche, bitte kurz warten.'
    throw new ApiError(res.status, message)
  }
  return res.status === 204 ? (undefined as T) : res.json()
}

export const api = {
  me: () => request<{ username: string }>('GET', '/api/auth/me'),
  login: (username: string, password: string) =>
    request<{ username: string }>('POST', '/api/auth/login', { username, password }),
  logout: () => request<void>('POST', '/api/auth/logout'),
  locate: (lat: number, lon: number, activity: Activity) =>
    request<LocateResponse>('GET', `/api/locations/locate?lat=${lat}&lon=${lon}&activity=${activity}`),
  listSmoked: () => request<SmokedList>('GET', '/api/smoked'),
  listOthers: () => request<OtherPin[]>('GET', '/api/smoked/others'),
  createSmoked: (activity: Activity, lat: number, lon: number, smokedOn: string, note: string, source: PinSource, participantIds: number[]) =>
    request<SmokedItem>('POST', '/api/smoked', { activity, lat, lon, smokedOn, note, source, participantIds }),
  /** Position changes are only accepted for manual entries. */
  updateSmoked: (id: number, smokedOn: string, note: string, participantIds: number[], position?: { lat: number; lon: number }) =>
    request<SmokedItem>('PUT', `/api/smoked/${id}`, { smokedOn, note, participantIds, ...position }),
  /** Removes the current user from someone else's pin. */
  leaveSmoked: (id: number) => request<void>('DELETE', `/api/smoked/${id}/participation`),
  users: () => request<UserRef[]>('GET', '/api/users'),
  deleteSmoked: (id: number) => request<void>('DELETE', `/api/smoked/${id}`),
  zones: (b: { south: number; west: number; north: number; east: number }, signal: AbortSignal) =>
    request<ZonesResponse>(
      'GET',
      `/api/zones?south=${b.south.toFixed(5)}&west=${b.west.toFixed(5)}&north=${b.north.toFixed(5)}&east=${b.east.toFixed(5)}`,
      undefined,
      signal,
    ),
}

export const todayIso = () => new Date().toLocaleDateString('sv-SE')

export const formatDate = (iso: string) =>
  new Date(iso + 'T00:00:00').toLocaleDateString('de-DE', { day: '2-digit', month: '2-digit', year: 'numeric' })

const countryNames = new Intl.DisplayNames(['de'], { type: 'region' })
export const countryName = (code: string) => countryNames.of(code) ?? code

/** "Stadt", "Gemeinde"/"Markt" (official designation) or "Ort". */
export const kindLabel = (p: { kind: LocationKind; bez: string }) => (p.kind === 'Place' ? 'Ort' : p.bez)

/** Bundesland in Germany, otherwise "Land · Region". */
export const regionLabel = (p: { countryCode: string; region: string }) =>
  p.countryCode === 'DE' ? p.region : [countryName(p.countryCode), p.region].filter(Boolean).join(' · ')

/** Grouping key for the list: Bundesland in Germany, country elsewhere. */
export const groupLabel = (p: { countryCode: string; region: string }) =>
  p.countryCode === 'DE' ? p.region : countryName(p.countryCode)

/** "mit Anna, Ben" */
export const withLabel = (names: string[]) => (names.length ? `mit ${names.join(', ')}` : '')
