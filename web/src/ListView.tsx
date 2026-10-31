import { useMemo, useState } from 'react'
import { formatDate, groupLabel, kindLabel, regionLabel, type SmokedItem } from './api'
import { formatCoords } from './coords'

type SortKey = 'date-desc' | 'date-asc' | 'name' | 'group'

const SORTERS: Record<SortKey, (a: SmokedItem, b: SmokedItem) => number> = {
  'date-desc': (a, b) => b.smokedOn.localeCompare(a.smokedOn) || b.id - a.id,
  'date-asc': (a, b) => a.smokedOn.localeCompare(b.smokedOn) || a.id - b.id,
  name: (a, b) => a.name.localeCompare(b.name, 'de'),
  // Germany first, then other countries
  group: (a, b) =>
    Number(a.countryCode !== 'DE') - Number(b.countryCode !== 'DE') ||
    groupLabel(a).localeCompare(groupLabel(b), 'de') ||
    a.name.localeCompare(b.name, 'de'),
}

interface Props {
  items: SmokedItem[]
  totalCities: number
  onShowOnMap: (item: SmokedItem) => void
  onEdit: (item: SmokedItem) => void
  onDelete: (id: number) => Promise<void>
}

export default function ListView({ items, totalCities, onShowOnMap, onEdit, onDelete }: Props) {
  const [query, setQuery] = useState('')
  const [sort, setSort] = useState<SortKey>('date-desc')
  const [groupFilter, setGroupFilter] = useState<string | null>(null)
  const [confirmDelete, setConfirmDelete] = useState<number | null>(null)

  // Locations can be smoked several times: progress counts distinct locations, not pins.
  const stats = useMemo(() => {
    const distinct = (list: SmokedItem[]) => new Set(list.map(i => i.locationId)).size
    const abroad = items.filter(i => i.countryCode !== 'DE')
    return {
      cities: distinct(items.filter(i => i.kind === 'City')),
      municipalities: distinct(items.filter(i => i.kind === 'Municipality')),
      abroad: distinct(abroad),
      countries: new Set(abroad.map(i => i.countryCode)).size,
      pins: items.length,
    }
  }, [items])

  /** Per pin: which visit of its location it is (by date) and how many visits there are in total. */
  const visits = useMemo(() => {
    const byLocation = new Map<number, SmokedItem[]>()
    for (const i of items) byLocation.set(i.locationId, [...(byLocation.get(i.locationId) ?? []), i])
    const result = new Map<number, { nth: number; total: number }>()
    for (const pins of byLocation.values()) {
      pins.sort(SORTERS['date-asc']).forEach((p, idx) => result.set(p.id, { nth: idx + 1, total: pins.length }))
    }
    return result
  }, [items])

  const groups = useMemo(() => {
    const counts = new Map<string, { count: number; germany: boolean }>()
    for (const i of items) {
      const key = groupLabel(i)
      counts.set(key, { count: (counts.get(key)?.count ?? 0) + 1, germany: i.countryCode === 'DE' })
    }
    return [...counts].sort(
      (a, b) => Number(!a[1].germany) - Number(!b[1].germany) || b[1].count - a[1].count || a[0].localeCompare(b[0], 'de'),
    )
  }, [items])

  const visible = useMemo(() => {
    const q = query.trim().toLocaleLowerCase('de')
    return items
      .filter(i => !groupFilter || groupLabel(i) === groupFilter)
      .filter(i => !q || [i.name, regionLabel(i), i.note ?? ''].some(s => s.toLocaleLowerCase('de').includes(q)))
      .sort(SORTERS[sort])
  }, [items, query, sort, groupFilter])

  const percent = totalCities > 0 ? (stats.cities / totalCities) * 100 : 0

  return (
    <div className="list-view">
      <section className="list-summary">
        <div className="big-number">
          <strong>{stats.cities}</strong>
          <span className="muted">von {totalCities.toLocaleString('de-DE')} deutschen Städten eingeraucht</span>
        </div>
        <div className="progress"><div style={{ width: `${percent}%` }} /></div>
        <span className="muted small">
          {percent.toLocaleString('de-DE', { maximumFractionDigits: 2 })} %
          {stats.municipalities > 0 && ` · ${stats.municipalities} ${stats.municipalities === 1 ? 'Gemeinde' : 'Gemeinden'}`}
          {stats.abroad > 0 && ` · ${stats.abroad} ${stats.abroad === 1 ? 'Ort' : 'Orte'} in ${stats.countries} ${stats.countries === 1 ? 'Land' : 'Ländern'} 🌍`}
          {stats.pins > 0 && ` · ${stats.pins} ${stats.pins === 1 ? 'Pin' : 'Pins'} insgesamt`}
        </span>
        {groups.length > 0 && (
          <div className="state-chips">
            {groups.map(([group, { count, germany }]) => (
              <button
                key={group}
                className={`chip${groupFilter === group ? ' active' : ''}${germany ? '' : ' abroad'}`}
                onClick={() => setGroupFilter(f => (f === group ? null : group))}
                aria-pressed={groupFilter === group}
              >
                {group} <strong>{count}</strong>
              </button>
            ))}
          </div>
        )}
      </section>

      {items.length > 0 && (
        <div className="list-toolbar">
          <input type="search" value={query} onChange={e => setQuery(e.target.value)} placeholder="Ort, Region, Land oder Notiz suchen…" />
          <select value={sort} onChange={e => setSort(e.target.value as SortKey)} aria-label="Sortierung">
            <option value="date-desc">Neueste zuerst</option>
            <option value="date-asc">Älteste zuerst</option>
            <option value="name">Name A–Z</option>
            <option value="group">Bundesland / Land</option>
          </select>
        </div>
      )}

      {items.length === 0 && <p className="empty muted">Noch nichts eingeraucht. Los geht's! 🌿</p>}
      {items.length > 0 && visible.length === 0 && <p className="empty muted">Keine Treffer.</p>}

      <ul className="city-cards">
        {visible.map(item => (
          <li key={item.id} className="city-card">
            <div className="card-head">
              <h3>{item.name}</h3>
              <span className="badges">
                {(visits.get(item.id)?.total ?? 1) > 1 && (
                  <span className="badge visit" title={`${visits.get(item.id)!.total}× eingeraucht`}>
                    {visits.get(item.id)!.nth}. Mal
                  </span>
                )}
                <span className={`badge kind-${item.kind.toLowerCase()}`}>{kindLabel(item)}</span>
              </span>
            </div>
            <p className="muted">
              {regionLabel(item)} · {formatDate(item.smokedOn)}
            </p>
            {item.note && <p className="note">{item.note}</p>}
            <p className="coords">
              {item.source === 'Manual' ? '✍️ manuell' : '📍 GPS'} · {formatCoords(item.lat, item.lon)}
            </p>
            {confirmDelete === item.id ? (
              <div className="actions">
                <span>Wirklich löschen?</span>
                <button onClick={() => setConfirmDelete(null)}>Nein</button>
                <button className="danger" onClick={() => onDelete(item.id).then(() => setConfirmDelete(null))}>Löschen</button>
              </div>
            ) : (
              <div className="actions">
                <button onClick={() => onShowOnMap(item)}>Auf Karte</button>
                <button onClick={() => onEdit(item)}>Bearbeiten</button>
                <button className="danger" onClick={() => setConfirmDelete(item.id)}>Löschen</button>
              </div>
            )}
          </li>
        ))}
      </ul>

      <p className="disclaimer">
        Verbotszonen nach KCanG §5 (nur Deutschland) aus OpenStreetMap, vereinfacht als 100-m-Radius. Angaben ohne Gewähr.
        Orte: © GeoBasis-DE / BKG (VG250) · GeoNames (CC BY 4.0).
      </p>
    </div>
  )
}
