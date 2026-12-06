// Easter egg and debugging aid: tapping the logo in the top bar shows the viewport values the device reports and
// paints the page background magenta, so any area the app does not cover shows up. Found the iOS home-screen
// viewport bug (see .standalone in styles.css); kept for the next time a device misbehaves.

function inset(side: 'top' | 'bottom') {
  const probe = document.createElement('div')
  probe.style.cssText = `position:fixed;visibility:hidden;padding-top:env(safe-area-inset-${side},0px)`
  document.body.appendChild(probe)
  const px = getComputedStyle(probe).paddingTop
  probe.remove()
  return px
}

function report() {
  const nav = navigator as Navigator & { standalone?: boolean }
  const root = document.getElementById('root')!.getBoundingClientRect()
  const meta = document.querySelector('meta[name="apple-mobile-web-app-status-bar-style"]')?.getAttribute('content')
  return [
    `standalone: ${nav.standalone} · display-mode standalone: ${matchMedia('(display-mode: standalone)').matches}`,
    `status bar meta: ${meta}`,
    `screen: ${screen.width}×${screen.height} @${devicePixelRatio}x`,
    `inner: ${innerWidth}×${innerHeight} · visualViewport: ${Math.round(visualViewport?.height ?? 0)}`,
    `html clientHeight: ${document.documentElement.clientHeight} · #root: ${Math.round(root.top)}–${Math.round(root.bottom)}`,
    `safe area top: ${inset('top')} · bottom: ${inset('bottom')}`,
    `100vh: ${measure('100vh')} · 100lvh: ${measure('100lvh')} · 100dvh: ${measure('100dvh')}`,
  ].join('\n')
}

function measure(height: string) {
  const probe = document.createElement('div')
  probe.style.cssText = `position:absolute;visibility:hidden;height:${height}`
  document.body.appendChild(probe)
  const px = probe.getBoundingClientRect().height
  probe.remove()
  return Math.round(px)
}

let panel: HTMLPreElement | null = null

function toggle() {
  if (panel) {
    panel.remove()
    panel = null
    document.documentElement.style.background = ''
    document.body.style.background = ''
    return
  }
  document.documentElement.style.background = '#ff00ff'
  document.body.style.background = '#ff00ff'
  panel = document.createElement('pre')
  panel.style.cssText =
    'position:fixed;left:8px;right:8px;top:45%;z-index:9999;margin:0;padding:10px;border-radius:10px;' +
    'background:rgba(0,0,0,.85);color:#fff;font:12px/1.4 ui-monospace,monospace;white-space:pre-wrap;'
  panel.textContent = report() + '\n\n(Logo nochmal tippen zum Schließen)'
  document.body.appendChild(panel)
}

document.addEventListener('click', e => {
  if ((e.target as Element).closest('.brand img')) toggle()
})
