export interface Coords {
  lat: number
  lon: number
}

const NUM = String.raw`(\d+(?:[.,]\d+)?)`
// One coordinate in degrees/minutes/seconds, e.g. 49°24'33.8"N or N 49° 24.563'
const DMS = new RegExp(
  String.raw`([NSEOW])?\s*${NUM}\s*°\s*(?:${NUM}\s*['′]\s*)?(?:${NUM}\s*(?:["″]|'')\s*)?([NSEOW])?`,
  'gi',
)

const toNumber = (s: string | undefined) => (s ? Number(s.replace(',', '.')) : 0)
const isLon = (h: string) => /[EOW]/i.test(h)

/**
 * Parses coordinates as copied from map apps or GPS devices:
 * "49.4094, 8.6939", "49,4094 8,6939", "49.4094° N, 8.6939° E", "49°24'33.8"N 8°41'38.0"E".
 * Latitude first unless hemisphere letters say otherwise.
 */
export function parseCoordinates(input: string): Coords | null {
  const text = input.trim().replace(/[’`]/g, "'").replace(/[”“]/g, '"')
  if (!text) return null

  let values: { value: number; hemisphere: string }[]
  if (/[°'"]/.test(text)) {
    values = [...text.matchAll(DMS)].map(m => ({
      value: toNumber(m[2]) + toNumber(m[3]) / 60 + toNumber(m[4]) / 3600,
      hemisphere: (m[1] ?? m[5] ?? '').toUpperCase(),
    }))
  } else {
    // With a dot present, commas are separators; otherwise commas are decimal separators.
    const numberPattern = text.includes('.') ? /([NSEOW])?\s*(-?\d+(?:\.\d+)?)\s*([NSEOW])?/gi : /([NSEOW])?\s*(-?\d+(?:,\d+)?)\s*([NSEOW])?/gi
    values = [...text.matchAll(numberPattern)].map(m => ({
      value: toNumber(m[2]),
      hemisphere: (m[1] ?? m[3] ?? '').toUpperCase(),
    }))
  }
  if (values.length !== 2 || values.some(v => !Number.isFinite(v.value))) return null

  let [first, second] = values
  if (isLon(first.hemisphere) && !isLon(second.hemisphere)) [first, second] = [second, first]
  const lat = /S/.test(first.hemisphere) ? -Math.abs(first.value) : first.value
  const lon = /W/.test(second.hemisphere) ? -Math.abs(second.value) : second.value

  if (lat < -90 || lat > 90 || lon < -180 || lon > 180) return null
  return { lat, lon }
}

export const formatCoords = (lat: number, lon: number) => `${lat.toFixed(5)}, ${lon.toFixed(5)}`

/** Germany spans ~47–55° N and ~6–15° E, so swapped input is easy to spot. */
export const looksSwapped = ({ lat, lon }: Coords) => lat >= 5 && lat <= 16 && lon >= 47 && lon <= 56
