import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import 'leaflet/dist/leaflet.css'
import './styles.css'
import App from './App'

// On the iOS home screen the app covers the whole screen, but with a translucent status bar iOS reports a
// viewport that is shorter by the status bar height, leaving a white strip at the bottom. There the real
// screen size is used instead (screen.width/height stay in portrait orientation on iOS).
const standalone = (navigator as Navigator & { standalone?: boolean }).standalone === true
if (standalone) {
  document.documentElement.classList.add('standalone')
  const fitToScreen = () => {
    const portrait = window.matchMedia('(orientation: portrait)').matches
    const height = portrait ? Math.max(screen.width, screen.height) : Math.min(screen.width, screen.height)
    document.documentElement.style.setProperty('--app-height', `${height}px`)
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
