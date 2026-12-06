import type { Activity } from './api'

/** Everything that differs between "einrauchen" and "Bierchen"; the rest of the app is shared. */
export interface ActivityTexts {
  emoji: string
  /** Tab label. */
  tab: string
  /** Main button and GPS dialog title. */
  action: string
  /** Short main button label when both buttons are shown side by side. */
  short: string
  submit: string
  submitAgain: string
  /** Past participle: "eingeraucht am …", "von 2.057 Städten eingeraucht". */
  done: string
  participants: string
  empty: string
  /** Question when a participant removes themselves. */
  leave: string
  /** CSS class that sets the accent colours. */
  theme: string
}

export const ACTIVITIES: Record<Activity, ActivityTexts> = {
  Smoke: {
    emoji: '🌿',
    tab: 'Einrauchen',
    action: 'Hier einrauchen',
    short: 'Einrauchen',
    submit: 'Einrauchen',
    submitAgain: 'Nochmal einrauchen',
    done: 'eingeraucht',
    participants: 'Mitraucher',
    empty: "Noch nichts eingeraucht. Los geht's! 🌿",
    leave: 'Dich aus diesem Einrauchen entfernen?',
    theme: 'theme-smoke',
  },
  Beer: {
    emoji: '🍺',
    tab: 'Bierchen',
    action: 'Hier lecker Bierchen',
    short: 'Bierchen',
    submit: 'Prost!',
    submitAgain: 'Nochmal Prost!',
    done: 'angestoßen',
    participants: 'Mittrinker',
    empty: 'Noch kein Bierchen getrunken. Prost! 🍺',
    leave: 'Dich aus diesem Bierchen entfernen?',
    theme: 'theme-beer',
  },
}

export const ACTIVITY_LIST: Activity[] = ['Smoke', 'Beer']
