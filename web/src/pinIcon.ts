import L from 'leaflet'

const leaf =
  'M16 8.5c1.6 2.6 1.9 5.1 1 7.6 1.7-1.7 3.8-2.6 6-2.7-1.2 2.3-3.1 3.7-5.4 4.2 1.5.4 2.8 1.2 3.7 2.3-2 .3-3.8-.2-5.3-1.4V22h-.8v-3.5c-1.5 1.2-3.3 1.7-5.3 1.4.9-1.1 2.2-1.9 3.7-2.3-2.3-.5-4.2-1.9-5.4-4.2 2.2.1 4.3 1 6 2.7-.9-2.5-.6-5 1-7.6z'

/** Pin needle with a leaf, anchored at its tip. */
function makePinIcon(fill: string, stroke: string, className: string) {
  return L.divIcon({
    className: `pin-icon ${className}`,
    html: `<svg viewBox="0 0 32 40" width="32" height="40" aria-hidden="true">
      <path d="M16 0C7.2 0 0 7 0 15.7 0 27.5 16 40 16 40s16-12.5 16-24.3C32 7 24.8 0 16 0z" fill="${fill}" stroke="${stroke}" stroke-width="1.2"/>
      <circle cx="16" cy="15.5" r="9" fill="#fff"/>
      <path d="${leaf}" fill="${fill}"/>
    </svg>`,
    iconSize: [32, 40],
    iconAnchor: [16, 40],
    popupAnchor: [0, -36],
  })
}

/** Own pins. */
export const pinIcon = makePinIcon('#2f9e44', '#14281d', 'own')

/** Other users' pins. */
export const otherPinIcon = makePinIcon('#9aa1a7', '#495057', 'other')

export const positionIcon = L.divIcon({
  className: 'position-icon',
  html: '<span></span>',
  iconSize: [18, 18],
  iconAnchor: [9, 9],
})
