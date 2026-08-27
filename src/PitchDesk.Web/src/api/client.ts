import { InteractionRequiredAuthError } from '@azure/msal-browser'
import { getApiScope, getMsal } from '../auth/msal'

export class ApiError extends Error {
  status: number
  fieldErrors: Record<string, string[]>

  constructor(message: string, status: number, fieldErrors: Record<string, string[]> = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.fieldErrors = fieldErrors
  }

  /** The first field message, which is what a form usually wants to show. */
  get firstFieldError(): string | null {
    const values = Object.values(this.fieldErrors)
    return values.length > 0 && values[0].length > 0 ? values[0][0] : null
  }
}

async function accessToken(): Promise<string> {
  const msal = getMsal()
  const account = msal.getActiveAccount() ?? msal.getAllAccounts()[0]
  if (!account) throw new ApiError('You are not signed in.', 401)

  try {
    const result = await msal.acquireTokenSilent({ scopes: [getApiScope()], account })
    return result.accessToken
  } catch (error) {
    if (error instanceof InteractionRequiredAuthError) {
      await msal.acquireTokenRedirect({ scopes: [getApiScope()], account })
    }
    throw error
  }
}

async function toError(response: Response): Promise<ApiError> {
  let message = `Request failed (${response.status}).`
  let fieldErrors: Record<string, string[]> = {}

  try {
    const body = await response.json()
    if (body?.errors && typeof body.errors === 'object') {
      fieldErrors = body.errors as Record<string, string[]>
      const first = Object.values(fieldErrors)[0]
      if (first?.length) message = first[0]
    } else if (body?.detail) {
      message = body.detail
    } else if (body?.title) {
      message = body.title
    }
  } catch {
    // Non-JSON error body. The status-based message above will do.
  }

  return new ApiError(message, response.status, fieldErrors)
}

interface RequestOptions {
  method?: string
  body?: unknown
  anonymous?: boolean
}

export async function api<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = {}

  if (!options.anonymous) {
    headers.Authorization = `Bearer ${await accessToken()}`
  }

  let body: BodyInit | undefined
  if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json'
    body = JSON.stringify(options.body)
  }

  const response = await fetch(path, { method: options.method ?? 'GET', headers, body })

  if (!response.ok) throw await toError(response)
  if (response.status === 204) return undefined as T

  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

export async function uploadFile<T>(path: string, file: File): Promise<T> {
  const form = new FormData()
  form.append('file', file)

  const response = await fetch(path, {
    method: 'POST',
    headers: { Authorization: `Bearer ${await accessToken()}` },
    body: form,
  })

  if (!response.ok) throw await toError(response)
  return (await response.json()) as T
}

export async function downloadFile(path: string, fallbackName: string): Promise<void> {
  const response = await fetch(path, {
    headers: { Authorization: `Bearer ${await accessToken()}` },
  })

  if (!response.ok) throw await toError(response)

  const blob = await response.blob()
  const disposition = response.headers.get('Content-Disposition') ?? ''
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)
  const name = match ? decodeURIComponent(match[1]) : fallbackName

  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = name
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  URL.revokeObjectURL(url)
}
