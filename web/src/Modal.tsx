import { type ReactNode, useEffect } from 'react'

interface Props {
  title: string
  onClose: () => void
  /** Extra class on the backdrop, e.g. an activity theme. */
  className?: string
  children: ReactNode
}

export default function Modal({ title, onClose, className, children }: Props) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  return (
    <div className={className ? `modal-backdrop ${className}` : 'modal-backdrop'} onMouseDown={e => e.target === e.currentTarget && onClose()}>
      <div className="modal" role="dialog" aria-modal="true" aria-label={title}>
        <header>
          <h2>{title}</h2>
          <button className="icon-button" onClick={onClose} aria-label="Schließen">✕</button>
        </header>
        {children}
      </div>
    </div>
  )
}
