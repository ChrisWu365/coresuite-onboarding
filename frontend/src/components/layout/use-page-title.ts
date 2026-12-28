import { useEffect } from 'react'

/**
 * AC-47.18: the browser tab of a page, "<page> · CoreSuite". Only the component that draws a page's heading calls it, never a
 * layout around it: a parent's effect runs after its child's and would replace the page's own title.
 */
export function usePageTitle(page: string | undefined) {
  useEffect(() => {
    if (page) document.title = `${page} · CoreSuite`
  }, [page])
}
