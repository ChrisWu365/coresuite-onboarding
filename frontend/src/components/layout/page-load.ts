import { pageEnding } from '@/lib/page-ending'

// The two full page loads of the company screens, in one place so a test can replace them (jsdom cannot navigate).

/** Opens the dashboard with nothing in memory from the company that was open before. */
export const loadHome = () => {
  pageEnding()
  window.location.assign('/app')
}

/** Starts the application again, for example once access has returned. */
export const reloadPage = () => {
  pageEnding()
  window.location.reload()
}

/** The account pages are server-rendered, outside the app. */
export const loadAccountSecurity = () => {
  pageEnding()
  window.location.assign('/account/security')
}
