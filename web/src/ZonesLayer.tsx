import L from 'leaflet'
import { useCallback, useEffect, useRef, useState } from 'react'
import { GeoJSON, useMap, useMapEvents } from 'react-leaflet'
import { api } from './api'
import type { Zones } from './zones'

export const ZONES_MIN_ZOOM = 15
const DEBOUNCE_MS = 800

/** The KCanG only applies in Germany; abroad no zones are shown. */
const GERMANY = L.latLngBounds([47.27, 5.87], [55.06, 15.04])

export type ZonesStatus = 'zoom' | 'abroad' | 'loading' | 'ok' | 'partial' | 'error'

export default function ZonesLayer({ onStatus }: { onStatus: (status: ZonesStatus, message?: string) => void }) {
  const map = useMap()
  const [zones, setZones] = useState<{ data: Zones; version: number } | null>(null)
  const fetchedBounds = useRef<L.LatLngBounds | null>(null)
  const abort = useRef<AbortController | null>(null)
  const timer = useRef<number | undefined>(undefined)

  const update = useCallback(() => {
    window.clearTimeout(timer.current)
    if (map.getZoom() < ZONES_MIN_ZOOM) {
      abort.current?.abort()
      onStatus('zoom')
      return
    }
    const view = map.getBounds()
    if (!GERMANY.intersects(view)) {
      abort.current?.abort()
      onStatus('abroad')
      return
    }
    if (fetchedBounds.current?.contains(view)) {
      onStatus('ok')
      return
    }

    timer.current = window.setTimeout(async () => {
      abort.current?.abort()
      const controller = new AbortController()
      abort.current = controller
      // Fetch a padded area so small pans don't trigger new requests; the backend caches per tile.
      const target = view.pad(0.25)
      onStatus('loading')
      try {
        const [res, { buildZones }] = await Promise.all([
          api.zones({ south: target.getSouth(), west: target.getWest(), north: target.getNorth(), east: target.getEast() }, controller.signal),
          // Loaded lazily: turf is large and only needed once zones are shown.
          import('./zones'),
        ])
        const data = buildZones(res.elements)
        // Incomplete results are retried on the next map move.
        fetchedBounds.current = res.incomplete ? null : target
        setZones(prev => ({ data, version: (prev?.version ?? 0) + 1 }))
        onStatus(res.incomplete ? 'partial' : 'ok')
      } catch (err) {
        if (controller.signal.aborted) return
        onStatus('error', err instanceof Error ? err.message : 'Verbotszonen konnten nicht geladen werden.')
      }
    }, DEBOUNCE_MS)
  }, [map, onStatus])

  useMapEvents({ moveend: update })

  useEffect(() => {
    update()
    return () => {
      window.clearTimeout(timer.current)
      abort.current?.abort()
    }
  }, [update])

  if (!zones || map.getZoom() < ZONES_MIN_ZOOM) return null
  return (
    <>
      <GeoJSON
        key={`f${zones.version}`}
        data={zones.data.forbidden}
        interactive={false}
        style={{ color: '#e03131', weight: 1, fillColor: '#e03131', fillOpacity: 0.28 }}
      />
      <GeoJSON
        key={`p${zones.version}`}
        data={zones.data.pedestrian}
        interactive={false}
        style={{ color: '#f08c00', weight: 6, opacity: 0.75, fillColor: '#f08c00', fillOpacity: 0.3 }}
      />
    </>
  )
}
