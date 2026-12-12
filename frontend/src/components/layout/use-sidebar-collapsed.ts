import { useState } from 'react'

const storageKey = 'coresuite.sidebar-collapsed'

// Storage can throw (private mode, blocked cookies): the sidebar then works for this page view only.
function read(): boolean {
  try {
    return window.localStorage.getItem(storageKey) === 'true'
  } catch {
    return false
  }
}

function write(collapsed: boolean) {
  try {
    window.localStorage.setItem(storageKey, String(collapsed))
  } catch {
    // Not remembered; the choice still applies until the page reloads.
  }
}

/** Whether the desktop sidebar is the 64 px icon rail; the choice is remembered per browser. */
export function useSidebarCollapsed(): [collapsed: boolean, toggle: () => void] {
  const [collapsed, setCollapsed] = useState(read)
  const toggle = () => {
    setCollapsed(!collapsed)
    write(!collapsed)
  }
  return [collapsed, toggle]
}
