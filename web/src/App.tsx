import { useEffect, useState } from 'react'
import { api, setUnauthorizedHandler } from './api'
import LoginPage from './LoginPage'
import MapPage from './MapPage'

type Session = { state: 'loading' } | { state: 'anonymous' } | { state: 'user'; username: string }

export default function App() {
  const [session, setSession] = useState<Session>({ state: 'loading' })

  useEffect(() => {
    setUnauthorizedHandler(() => setSession({ state: 'anonymous' }))
    api.me()
      .then(me => setSession({ state: 'user', username: me.username }))
      .catch(() => setSession({ state: 'anonymous' }))
  }, [])

  if (session.state === 'loading') return <div className="splash">Lade…</div>
  if (session.state === 'anonymous')
    return <LoginPage onLogin={username => setSession({ state: 'user', username })} />

  return (
    <MapPage
      username={session.username}
      onLogout={async () => {
        await api.logout().catch(() => {})
        setSession({ state: 'anonymous' })
      }}
    />
  )
}
