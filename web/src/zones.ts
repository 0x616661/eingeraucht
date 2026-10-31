import buffer from '@turf/buffer'
import { featureCollection, lineString, point, polygon } from '@turf/helpers'
import union from '@turf/union'
import type { Feature, FeatureCollection, LineString, MultiPolygon, Point, Polygon } from 'geojson'

/** KCanG §5: no consumption within sight of these places, assumed as 100 m. */
const BUFFER_METERS = 100

export interface Zones {
  /** Union of 100 m buffers around schools, kindergartens, playgrounds and sports facilities. */
  forbidden: FeatureCollection<Polygon | MultiPolygon>
  /** Pedestrian zones (consumption forbidden 7–20 h). */
  pedestrian: FeatureCollection<LineString | Polygon>
}

/** OSM element as delivered by /api/zones (Overpass "out geom", slimmed by the backend). */
export interface OsmElement {
  type: 'node' | 'way' | 'relation'
  lat?: number
  lon?: number
  geometry?: { lat: number; lon: number }[]
  members?: { type: string; role: string; geometry?: { lat: number; lon: number }[] }[]
  tags?: Record<string, string>
}

type Shape = Feature<Point | LineString | Polygon>

function ringOrLine(coords: { lat: number; lon: number }[], allowPolygon: boolean): Shape | null {
  if (coords.length < 2) return null
  const positions = coords.map(c => [c.lon, c.lat])
  const first = positions[0]
  const last = positions[positions.length - 1]
  const closed = positions.length >= 4 && first[0] === last[0] && first[1] === last[1]
  return closed && allowPolygon ? polygon([positions]) : lineString(positions)
}

function toShapes(el: OsmElement, allowPolygon = true): Shape[] {
  if (el.type === 'node' && el.lat !== undefined && el.lon !== undefined) return [point([el.lon, el.lat])]
  if (el.type === 'way' && el.geometry) return [ringOrLine(el.geometry, allowPolygon)].filter(s => s !== null)
  if (el.type === 'relation' && el.members) {
    return el.members
      .filter(m => m.type === 'way' && m.geometry && m.role !== 'inner')
      .map(m => ringOrLine(m.geometry!, allowPolygon))
      .filter(s => s !== null)
  }
  return []
}

/** Turns OSM elements into displayable zones: 100 m buffers (merged) and pedestrian zones. */
export function buildZones(elements: OsmElement[]): Zones {
  const buffers: Feature<Polygon | MultiPolygon>[] = []
  const pedestrian: Feature<LineString | Polygon>[] = []

  for (const el of elements) {
    if (el.tags?.highway === 'pedestrian') {
      const isArea = el.tags.area === 'yes' || el.type === 'relation'
      for (const shape of toShapes(el, isArea)) {
        if (shape.geometry.type !== 'Point') pedestrian.push(shape as Feature<LineString | Polygon>)
      }
      continue
    }
    for (const shape of toShapes(el)) {
      const buffered = buffer(shape, BUFFER_METERS, { units: 'meters', steps: 6 })
      if (buffered) buffers.push(buffered as Feature<Polygon | MultiPolygon>)
    }
  }

  return { forbidden: featureCollection(mergeBuffers(buffers)), pedestrian: featureCollection(pedestrian) }
}

function mergeBuffers(buffers: Feature<Polygon | MultiPolygon>[]): Feature<Polygon | MultiPolygon>[] {
  if (buffers.length < 2) return buffers
  try {
    const merged = union(featureCollection(buffers))
    return merged ? [merged] : buffers
  } catch {
    // Robustness fallback: overlapping semi-transparent buffers still render acceptably.
    return buffers
  }
}
