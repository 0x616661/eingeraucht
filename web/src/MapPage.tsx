import type L from 'leaflet'
import { useCallback, useEffect, useMemo, useState } from 'react'
import { AttributionControl, MapContainer, Marker, Popup, TileLayer } from 'react-leaflet'
import { ACTIVITIES, ACTIVITY_LIST } from './activities'
import { type Activity, api, formatDate, kindLabel, type OtherPin, regionLabel, type SmokedItem, type SmokedList, type UserRef, withLabel } from './api'
import { formatCoords } from './coords'
import ListView from './ListView'
import ManualDialog from './ManualDialog'
import Modal from './Modal'
import PinForm from './PinForm'
import { PinActions, PinPeople } from './PinParts'
import { otherPinIcon, pinIcon, positionIcon } from './pinIcon'
import SmokeDialog from './SmokeDialog'
import ZonesLayer, { ZONES_MIN_ZOOM, type ZonesStatus } from './ZonesLayer'

const GERMANY: L.LatLngBoundsExpression = [[47.27, 5.87], [55.06, 15.04]]
const EUROPE: L.LatLngBoundsExpression = [[25, -35], [75, 65]]

type View = 'map' | 'list'
type PinMode = 'mine' | 'all'
/** One activity with its own map and list, or both together on one map. */
type Tab = Activity | 'Both'

const PIN_MODE_KEY = 'eingeraucht.pinMode'
const TAB_KEY = 'eingeraucht.tab'
const TABS: Tab[] = [...ACTIVITY_LIST, 'Both']

// Storage may be unavailable (private mode, blocked site data); the setting is just a convenience.
function readSetting(key: string) {
  try {
    return localStorage.getItem(key)
  } catch {
    return null
  }
}

function writeSetting(key: string, value: string) {
  try {
    localStorage.setItem(key, value)
  } catch {
    /* ignore */
  }
}

function readTab(): Tab {
  const stored = readSetting(TAB_KEY)
  return TABS.find(t => t === stored) ?? 'Smoke'
}

const tabIcon = (tab: Tab) => (tab === 'Both' ? '🗺️' : ACTIVITIES[tab].emoji)
const tabLabel = (tab: Tab) => (tab === 'Both' ? 'Beide' : ACTIVITIES[tab].tab)

/** Camera moves jump instead of fly when the system asks for reduced motion. */
const animateMap = () => !window.matchMedia('(prefers-reduced-motion: reduce)').matches

interface Props {
  username: string
  onLogout: () => void
}

export default function MapPage({ username, onLogout }: Props) {
  const [map, setMap] = useState<L.Map | null>(null)
  const [tab, setTab] = useState<Tab>(readTab)
  const [listView, setListView] = useState<View>('map')
  // The combined tab has no list of its own.
  const view: View = tab === 'Both' ? 'map' : listView
  const [list, setList] = useState<SmokedList | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [zonesOn, setZonesOn] = useState(true)
  const [zones, setZones] = useState<{ status: ZonesStatus; message?: string }>({ status: 'zoom' })
  const [smoking, setSmoking] = useState<Activity | null>(null)
  const [manual, setManual] = useState<Activity | null>(null)
  const [editing, setEditing] = useState<SmokedItem | null>(null)
  const [position, setPosition] = useState<[number, number] | null>(null)

  const [users, setUsers] = useState<UserRef[]>([])

  useEffect(() => {
    api.listSmoked().then(setList).catch(err => setLoadError(err.message))
    api.users().then(setUsers).catch(() => setUsers([]))
  }, [])

  const [pinMode, setPinMode] = useState<PinMode>(() => (readSetting(PIN_MODE_KEY) === 'all' ? 'all' : 'mine'))
  const [others, setOthers] = useState<OtherPin[] | null>(null)

  // Others' pins are (re)loaded each time the mode is switched on, so they are reasonably fresh.
  useEffect(() => {
    if (pinMode !== 'all') return
    setOthers(null)
    api.listOthers().then(setOthers).catch(err => setLoadError(err.message))
  }, [pinMode])

  function changePinMode(mode: PinMode) {
    setPinMode(mode)
    writeSetting(PIN_MODE_KEY, mode)
  }

  function changeTab(next: Tab) {
    setTab(next)
    writeSetting(TAB_KEY, next)
    map?.closePopup()
  }

  // The server returns pins of both activities; each tab shows its own.
  const inTab = useCallback((a: Activity) => tab === 'Both' || a === tab, [tab])
  const items = useMemo(() => list?.items.filter(i => inTab(i.activity)) ?? [], [list, inTab])
  const otherPins = useMemo(() => others?.filter(p => inTab(p.activity)) ?? null, [others, inTab])
  // Prohibited zones only matter for smoking.
  const zonesAvailable = tab !== 'Beer'

  const [flyTarget, setFlyTarget] = useState<[number, number] | null>(null)

  // The map stays mounted while the list is shown; Leaflet must re-measure once visible
  // again before flying anywhere, otherwise it computes with a zero-sized container.
  useEffect(() => {
    if (view !== 'map' || !map) return
    map.invalidateSize()
    if (flyTarget) {
      map.flyTo(flyTarget, Math.max(map.getZoom(), 14), { animate: animateMap() })
      setFlyTarget(null)
    }
  }, [view, map, flyTarget])

  const onZonesStatus = useCallback((status: ZonesStatus, message?: string) => setZones({ status, message }), [])

  const onPosition = useCallback(
    (lat: number, lon: number) => {
      setPosition([lat, lon])
      map?.flyTo([lat, lon], Math.max(map.getZoom(), 13), { animate: animateMap() })
    },
    [map],
  )

  function added(item: SmokedItem) {
    setList(l => l && { ...l, items: [item, ...l.items] })
    setSmoking(null)
    setManual(null)
    showOnMap(item)
  }

  function replaced(item: SmokedItem) {
    setList(l => l && { ...l, items: l.items.map(i => (i.id === item.id ? item : i)) })
    setEditing(null)
  }

  function dropItem(id: number) {
    setList(l => l && { ...l, items: l.items.filter(i => i.id !== id) })
    map?.closePopup()
  }

  async function remove(id: number) {
    await api.deleteSmoked(id)
    dropItem(id)
  }

  async function leave(id: number) {
    await api.leaveSmoked(id)
    dropItem(id)
  }

  function showOnMap(item: SmokedItem) {
    setListView('map')
    setFlyTarget([item.lat, item.lon])
  }

  const count = items.length
  const theme = tab === 'Both' ? '' : ` ${ACTIVITIES[tab].theme}`
  const editTexts = editing && ACTIVITIES[editing.activity]

  return (
    <div className={`app${theme}`}>
      <header className="topbar">
        <div className="brand">
          <img src="/favicon.svg" alt="" />
          <span>Eingeraucht</span>
        </div>
        {tab !== 'Both' && (
          <nav className="view-switch" aria-label="Ansicht">
            <button className={view === 'map' ? 'active' : ''} onClick={() => setListView('map')} aria-pressed={view === 'map'}>
              Karte
            </button>
            <button className={view === 'list' ? 'active' : ''} onClick={() => setListView('list')} aria-pressed={view === 'list'}>
              Liste <span className="count">{count}</span>
            </button>
          </nav>
        )}
        <div className="user">
          <span className="muted hide-narrow">{username}</span>
          <button onClick={onLogout}>Abmelden</button>
        </div>
      </header>

      <div className={view === 'map' ? 'map-view' : 'map-view hidden'}>
        <MapContainer ref={setMap} bounds={GERMANY} className="map" zoomControl={false} attributionControl={false} minZoom={3} maxBounds={EUROPE}>
          <TileLayer
            attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>-Mitwirkende · BKG · GeoNames'
            url="https://tile.openstreetmap.org/{z}/{x}/{y}.png"
            maxZoom={19}
          />
          {/* Short, one line: the full source credits are in the list view. */}
          <AttributionControl position="bottomright" prefix={false} />
          {zonesOn && zonesAvailable && <ZonesLayer onStatus={onZonesStatus} />}
          {position && <Marker position={position} icon={positionIcon} interactive={false} />}
          {pinMode === 'all' && otherPins?.map(pin => (
            <Marker key={`o${pin.id}`} position={[pin.lat, pin.lon]} icon={otherPinIcon[pin.activity]} zIndexOffset={-1000}>
              <Popup>
                <div className={`popup ${ACTIVITIES[pin.activity].theme}`}>
                  <h3>
                    {pin.name} <span className={`badge kind-${pin.kind.toLowerCase()}`}>{kindLabel(pin)}</span>
                  </h3>
                  <p className="muted">{regionLabel(pin)}</p>
                  <p>
                    {ACTIVITIES[pin.activity].emoji} {ACTIVITIES[pin.activity].done} von <strong>{pin.username}</strong> am {formatDate(pin.smokedOn)}
                  </p>
                  {pin.participants.length > 0 && <p className="people">👥 {withLabel(pin.participants)}</p>}
                </div>
              </Popup>
            </Marker>
          ))}
          {items.map(item => (
            <Marker key={item.id} position={[item.lat, item.lon]} icon={pinIcon[item.activity]}>
              <Popup>
                <div className={`popup ${ACTIVITIES[item.activity].theme}`}>
                  <h3>
                    {item.name} <span className={`badge kind-${item.kind.toLowerCase()}`}>{kindLabel(item)}</span>
                  </h3>
                  <p className="muted">
                    {regionLabel(item)} · {tab === 'Both' && `${ACTIVITIES[item.activity].emoji} `}
                    {ACTIVITIES[item.activity].done} am {formatDate(item.smokedOn)}
                  </p>
                  <PinPeople item={item} me={username} />
                  {item.note && <p className="note">{item.note}</p>}
                  <p className="coords">
                    {item.source === 'Manual' ? '✍️' : '📍'} {formatCoords(item.lat, item.lon)}
                  </p>
                  <PinActions item={item} onEdit={setEditing} onDelete={remove} onLeave={leave} />
                </div>
              </Popup>
            </Marker>
          ))}
        </MapContainer>

        <div className="map-controls">
          <div className="pin-mode glass" role="group" aria-label="Pins anzeigen">
            <button className={pinMode === 'mine' ? 'active' : ''} onClick={() => changePinMode('mine')} aria-pressed={pinMode === 'mine'}>
              Meine
            </button>
            <button className={pinMode === 'all' ? 'active' : ''} onClick={() => changePinMode('all')} aria-pressed={pinMode === 'all'}>
              Alle
            </button>
          </div>
          {(pinMode === 'all' || tab === 'Both') && (
            <span className="zones-hint glass">
              {pinMode === 'all' && otherPins === null ? 'Lade Pins der anderen…' : (
                <>
                  {ACTIVITY_LIST.filter(inTab).map(a => (
                    <span key={a} className="legend-item">
                      <i className={`swatch own ${ACTIVITIES[a].theme}`} /> {tab === 'Both' ? ACTIVITIES[a].emoji : 'meine'} {items.filter(i => i.activity === a).length}
                    </span>
                  ))}
                  {otherPins && pinMode === 'all' && (
                    <span className="legend-item">
                      <i className="swatch grey" /> andere {otherPins.length}
                    </span>
                  )}
                </>
              )}
            </span>
          )}
          {zonesAvailable && (
            <button className={zonesOn ? 'toggle glass on' : 'toggle glass'} onClick={() => setZonesOn(z => !z)} aria-pressed={zonesOn}>
              Verbotszonen
            </button>
          )}
          {zonesOn && zonesAvailable && (
            <span className={`zones-hint glass ${zones.status}`}>
              {zones.status === 'zoom' && `Ab Zoomstufe ${ZONES_MIN_ZOOM} sichtbar`}
              {zones.status === 'abroad' && 'Verbotszonen gibt es nur in Deutschland'}
              {zones.status === 'loading' && 'Lade Verbotszonen…'}
              {zones.status === 'error' && zones.message}
              {(zones.status === 'ok' || zones.status === 'partial') && (
                <>
                  <i className="swatch red" /> 100 m Schulen, Kitas, Spiel- & Sportplätze
                  <i className="swatch orange" /> Fußgängerzone 7–20 Uhr
                  {zones.status === 'partial' && <span className="error"> · unvollständig, Server überlastet</span>}
                </>
              )}
            </span>
          )}
        </div>

        <div className={tab === 'Both' ? 'smoke-actions dual' : 'smoke-actions'}>
          <button
            className="manual-button glass"
            onClick={() => setManual(tab === 'Both' ? 'Smoke' : tab)}
            aria-label="Manuell mit Koordinaten eintragen"
            title="Manuell mit Koordinaten eintragen"
          >
            +
          </button>
          {ACTIVITY_LIST.filter(inTab).map(a => (
            <button key={a} className={`smoke-button ${ACTIVITIES[a].theme}`} onClick={() => setSmoking(a)}>
              {ACTIVITIES[a].emoji} {tab === 'Both' ? ACTIVITIES[a].short : ACTIVITIES[a].action}
            </button>
          ))}
        </div>
      </div>

      {view === 'list' && tab !== 'Both' && (
        <ListView
          activity={tab}
          items={items}
          totalCities={list?.totalCities ?? 0}
          onShowOnMap={showOnMap}
          me={username}
          onEdit={setEditing}
          onDelete={remove}
          onLeave={leave}
        />
      )}

      {/* Top-level sections; stays visible on the map and the list. */}
      <nav className="tab-bar glass" aria-label="Bereich">
        {TABS.map(t => (
          <button
            key={t}
            className={t === tab ? `active${t === 'Both' ? '' : ` ${ACTIVITIES[t].theme}`}` : ''}
            onClick={() => changeTab(t)}
            aria-current={t === tab ? 'page' : undefined}
          >
            <span className="tab-icon" aria-hidden="true">{tabIcon(t)}</span>
            <span className="tab-label">{tabLabel(t)}</span>
          </button>
        ))}
      </nav>

      {loadError && <div className="toast error">{loadError}</div>}

      {smoking && <SmokeDialog activity={smoking} users={users} onClose={() => setSmoking(null)} onPosition={onPosition} onSmoked={added} />}

      {manual && <ManualDialog activity={manual} chooseActivity={tab === 'Both'} users={users} onClose={() => setManual(null)} onSaved={added} />}

      {editing?.source === 'Manual' && (
        <ManualDialog item={editing} activity={editing.activity} users={users} onClose={() => setEditing(null)} onSaved={replaced} />
      )}

      {editing?.source === 'Gps' && editTexts && (
        <Modal title={`${editing.name} bearbeiten`} onClose={() => setEditing(null)} className={editTexts.theme}>
          <p className="muted small">📍 GPS-Position {formatCoords(editing.lat, editing.lon)}. Die Position bleibt unverändert.</p>
          <PinForm
            initialDate={editing.smokedOn}
            initialNote={editing.note ?? ''}
            users={users}
            initialParticipantIds={editing.participants.map(p => p.id)}
            submitLabel="Speichern"
            participantsLabel={editTexts.participants}
            onCancel={() => setEditing(null)}
            onSubmit={async (smokedOn, note, participantIds) => replaced(await api.updateSmoked(editing.id, smokedOn, note, participantIds))}
          />
        </Modal>
      )}
    </div>
  )
}
