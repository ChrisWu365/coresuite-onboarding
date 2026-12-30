import { useEffect, useEffectEvent, useState } from 'react'

/**
 * A component in a chunk of its own, fetched once it is `wanted`. Not `lazy`, which throws to the root error page when the
 * fetch fails (offline, or a deploy replaced the hashed files under an open tab) and would take a changed form with it: the
 * caller says what a failure means. A change of `urgent` asks for it again. `load` must be the same function on every render.
 */
export function useChunk<T>(load: () => Promise<{ default: T }>, wanted: boolean, urgent: boolean, onFailed: () => void): Readonly<{ Part: T }> | undefined {
  const [loaded, setLoaded] = useState<{ Part: T }>()
  const failed = useEffectEvent(onFailed)

  useEffect(() => {
    if (loaded || !wanted) return
    let current = true
    load().then(
      (module) => {
        if (current) setLoaded({ Part: module.default })
      },
      () => {
        if (current) failed()
      },
    )
    return () => {
      current = false
    }
  }, [load, loaded, wanted, urgent])

  return loaded
}
