import L from 'leaflet'
import type { Activity } from './api'

const leaf =
  '<path d="M16 8.5c1.6 2.6 1.9 5.1 1 7.6 1.7-1.7 3.8-2.6 6-2.7-1.2 2.3-3.1 3.7-5.4 4.2 1.5.4 2.8 1.2 3.7 2.3-2 .3-3.8-.2-5.3-1.4V22h-.8v-3.5c-1.5 1.2-3.3 1.7-5.3 1.4.9-1.1 2.2-1.9 3.7-2.3-2.3-.5-4.2-1.9-5.4-4.2 2.2.1 4.3 1 6 2.7-.9-2.5-.6-5 1-7.6z" fill="FILL"/>'

/** Beer mug with foam head and handle. */
const mug =
  '<path d="M10.2 11.4c0-1.5 1.1-2.6 2.4-2.6.5-.9 1.5-1.4 2.5-1.4s2 .5 2.5 1.4c1.3 0 2.4 1.1 2.4 2.6z" fill="FILL"/>' +
  '<path d="M10.8 12.2h8.4v9.6a1 1 0 0 1-1 1h-6.4a1 1 0 0 1-1-1z" fill="FILL"/>' +
  '<path d="M19.2 13.6h2a1.9 1.9 0 0 1 1.9 1.9v2.6a1.9 1.9 0 0 1-1.9 1.9h-2v-1.5h1.8a.6.6 0 0 0 .6-.6v-2.2a.6.6 0 0 0-.6-.6h-1.8z" fill="FILL"/>' +
  '<path d="M13.4 14.4v6.2M16.6 14.4v6.2" stroke="#fff" stroke-width="1.1" stroke-linecap="round"/>'

const glyphs: Record<Activity, string> = { Smoke: leaf, Beer: mug }

/** Pin needle with the activity's symbol, anchored at its tip. */
function makePinIcon(activity: Activity, fill: string, stroke: string, className: string) {
  return L.divIcon({
    className: `pin-icon ${className}`,
    html: `<svg viewBox="0 0 32 40" width="32" height="40" aria-hidden="true">
      <path d="M16 0C7.2 0 0 7 0 15.7 0 27.5 16 40 16 40s16-12.5 16-24.3C32 7 24.8 0 16 0z" fill="${fill}" stroke="${stroke}" stroke-width="1.2"/>
      <circle cx="16" cy="15.5" r="9" fill="#fff"/>
      ${glyphs[activity].replaceAll('FILL', fill)}
    </svg>`,
    iconSize: [32, 40],
    iconAnchor: [16, 40],
    popupAnchor: [0, -36],
  })
}

/** Own pins: green leaf or amber mug. */
export const pinIcon: Record<Activity, L.DivIcon> = {
  Smoke: makePinIcon('Smoke', '#2f9e44', '#14281d', 'own'),
  Beer: makePinIcon('Beer', '#f59f00', '#5c3d00', 'own'),
}

/** Other users' pins, grey with the same symbol. */
export const otherPinIcon: Record<Activity, L.DivIcon> = {
  Smoke: makePinIcon('Smoke', '#9aa1a7', '#495057', 'other'),
  Beer: makePinIcon('Beer', '#9aa1a7', '#495057', 'other'),
}

export const positionIcon = L.divIcon({
  className: 'position-icon',
  html: '<span></span>',
  iconSize: [18, 18],
  iconAnchor: [9, 9],
})
