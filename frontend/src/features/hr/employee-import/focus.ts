/** A callback ref: the element takes the focus when it appears (a new step or a message), and is announced by that. */
export const focusOnMount = (element: HTMLElement | null) => element?.focus()
