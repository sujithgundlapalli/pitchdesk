/**
 * The backend sends every timestamp as a DateTimeOffset, so the JSON carries an explicit
 * "+00:00". That matters: a date-time string with no timezone designator is parsed as
 * *local* time by the ECMAScript spec, which silently shifts every displayed time by the
 * viewer's offset. With the offset present, `new Date(...)` is unambiguous and
 * `toLocale*` renders in whatever timezone the viewer is actually in.
 *
 * Everything formats through here so the five screens cannot drift apart.
 */

const MISSING = '—'

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return MISSING
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return MISSING
  return date.toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })
}

export function formatDate(iso: string | null | undefined): string {
  if (!iso) return MISSING
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return MISSING
  return date.toLocaleDateString(undefined, { dateStyle: 'medium' })
}

/** Whole days between then and now. Null for a missing or unparseable value. */
export function daysSince(iso: string | null | undefined): number | null {
  if (!iso) return null
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return null
  return Math.floor((Date.now() - date.getTime()) / 86_400_000)
}

/**
 * Midnight local at the start of the Nth most recent working day, counting today as the
 * first. Saturdays and Sundays are skipped, so on a Monday `workingDaysAgo(2)` returns
 * the start of the previous Friday and the window therefore covers the whole weekend.
 *
 * Local, not UTC, and deliberately so: "the last two working days" is a statement about
 * the viewer's own calendar, exactly like the date filters on History. No holiday
 * calendar - that would need a country, and a wrong one is worse than none.
 */
export function workingDaysAgo(days: number): Date {
  const cursor = new Date()
  cursor.setHours(0, 0, 0, 0)

  let counted = 0
  // Guard the loop: 10 working days is at most 14 calendar days, and a bad argument
  // should not spin.
  for (let step = 0; step < 400; step++) {
    const day = cursor.getDay()
    if (day !== 0 && day !== 6) {
      counted++
      if (counted >= days) break
    }
    cursor.setDate(cursor.getDate() - 1)
  }

  return cursor
}
