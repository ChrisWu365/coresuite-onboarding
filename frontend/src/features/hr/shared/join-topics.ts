/** "allergies and manual lifting", "a, b and c". */
export const joinTopics = (topics: string[]) => (topics.length < 2 ? topics.join('') : `${topics.slice(0, -1).join(', ')} and ${topics.at(-1)}`)
