import { fireEvent } from '@testing-library/react'

/** Fills the quiz editor of a dialog with three valid questions of two options each (the first option is correct). */
export function fillQuiz(scope: Readonly<{ getByLabelText: (text: string) => HTMLElement }>) {
  for (const n of [1, 2, 3]) {
    fireEvent.change(scope.getByLabelText(`Question ${n} text`), { target: { value: `Question ${n}?` } })
    fireEvent.change(scope.getByLabelText(`Question ${n} option 1`), { target: { value: `Right ${n}` } })
    fireEvent.change(scope.getByLabelText(`Question ${n} option 2`), { target: { value: `Wrong ${n}` } })
  }
}
