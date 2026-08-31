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
