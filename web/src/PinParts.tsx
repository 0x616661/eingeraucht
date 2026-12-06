import { type ReactNode, useState } from 'react'
import { ACTIVITIES } from './activities'
import type { SmokedItem } from './api'

/** "von Tim · mit Julian, Anna" – who smoked together; the current user is left out. */
export function PinPeople({ item, me }: { item: SmokedItem; me: string }) {
  const others = item.participants.map(p => p.username).filter(name => name !== me)
  if (item.isOwner && others.length === 0) return null
  return (
    <p className="people">
      👥 {!item.isOwner && <>von <strong>{item.owner.username}</strong></>}
      {!item.isOwner && others.length > 0 && ' · '}
      {others.length > 0 && <>mit {others.join(', ')}</>}
    </p>
  )
}

interface ActionsProps {
  item: SmokedItem
  onEdit: (item: SmokedItem) => void
  onDelete: (id: number) => Promise<void>
  onLeave: (id: number) => Promise<void>
  /** Extra buttons shown first, e.g. "Auf Karte". */
  children?: ReactNode
}

/** Owners edit and delete; participants can only remove themselves. Both with inline confirmation. */
export function PinActions({ item, onEdit, onDelete, onLeave, children }: ActionsProps) {
  const [confirming, setConfirming] = useState(false)

  if (confirming) {
    return (
      <div className="actions">
        <span>{item.isOwner ? 'Wirklich löschen?' : ACTIVITIES[item.activity].leave}</span>
        <button onClick={() => setConfirming(false)}>Nein</button>
        <button className="danger" onClick={() => (item.isOwner ? onDelete(item.id) : onLeave(item.id))}>
          {item.isOwner ? 'Löschen' : 'Entfernen'}
        </button>
      </div>
    )
  }

  return (
    <div className="actions">
      {children}
      {item.isOwner ? (
        <>
          <button onClick={() => onEdit(item)}>Bearbeiten</button>
          <button className="danger" onClick={() => setConfirming(true)}>Löschen</button>
        </>
      ) : (
        <button className="danger" onClick={() => setConfirming(true)}>Mich entfernen</button>
      )}
    </div>
  )
}
