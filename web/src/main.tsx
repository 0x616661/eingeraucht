import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import 'leaflet/dist/leaflet.css'
import './styles.css'
import App from './App'

/** Top safe-area inset in px (status bar / Dynamic Island when the page reaches under it). */
function safeAreaTop() {
  const probe = document.createElement('div')
  probe.style.cssText = 'position:fixed;visibility:hidden;padding-top:env(safe-area-inset-top,0px)'
  document.body.appendChild(probe)
  const px = parseFloat(getComputedStyle(probe).paddingTop) || 0
  probe.remove()
  return px
}

/**
 * Started from the iOS home screen. Several signals, because a single one has proven unreliable:
 * navigator.standalone, the display-mode media query, and, as a fallback, an iPhone page that reaches under
 * the status bar in portrait, which only happens outside Safari's browser UI.
 */
function isHomeScreenApp() {
  if ((navigator as Navigator & { standalone?: boolean }).standalone === true) return true
  if (window.matchMedia('(display-mode: standalone), (display-mode: fullscreen)').matches) return true
  const iPhone = /iPhone|iPod/.test(navigator.userAgent)
  const portrait = window.matchMedia('(orientation: portrait)').matches
  return iPhone && portrait && safeAreaTop() > 0
}

// On the iOS home screen the app covers the whole screen, but with a translucent status bar iOS reports a
// viewport that is shorter than the screen, leaving a strip of page background at the bottom. There the real
// screen size is used instead (screen.width/height stay in portrait orientation on iOS).
if (isHomeScreenApp()) {
  document.documentElement.classList.add('standalone')
  const fitToScreen = () => {
    const portrait = window.matchMedia('(orientation: portrait)').matches
    const height = portrait ? Math.max(screen.width, screen.height) : Math.min(screen.width, screen.height)
    // Never shorter than what the browser reports, in case a future iOS fixes the viewport.
    document.documentElement.style.setProperty('--app-height', `${Math.max(height, window.innerHeight)}px`)
  }
  fitToScreen()
  window.addEventListener('resize', fitToScreen)
  window.addEventListener('orientationchange', fitToScreen)
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
