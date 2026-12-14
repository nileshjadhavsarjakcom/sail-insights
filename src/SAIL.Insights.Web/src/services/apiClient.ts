import { getAuthHeaders } from '../security/auth'

/** RFC 7807 problem returned by the API (403 for security, 400 for validation). */
export class ApiError extends Error {
  readonly status: number
  readonly restrictedKeys: string[]

  constructor(status: number, message: string, restrictedKeys: string[] = []) {
    super(message)
    this.status = status
    this.restrictedKeys = restrictedKeys
  }

  get isForbidden() {
    return this.status === 403
  }
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  const headers: Record<string, string> = { ...(await getAuthHeaders()) }
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  const response = await fetch(path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) })
  if (!response.ok) {
    let title = response.statusText
    let restrictedKeys: string[] = []
    try {
      const problem = await response.json()
      title = problem.title ?? title
      restrictedKeys = problem.restrictedKeys ?? []
    } catch {
      /* not JSON */
    }
    throw new ApiError(response.status, title, restrictedKeys)
  }
  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export const api = {
  get: <T>(path: string) => request<T>('GET', path),
  post: <T>(path: string, body: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),

  async download(path: string, body: unknown, fallbackName: string) {
    const response = await fetch(path, {
      method: 'POST',
      headers: { ...(await getAuthHeaders()), 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    })
    if (!response.ok) {
      const problem = await response.json().catch(() => ({}))
      throw new ApiError(response.status, problem.title ?? response.statusText)
    }
    const disposition = response.headers.get('Content-Disposition') ?? ''
    const name = /filename="?([^";]+)"?/.exec(disposition)?.[1] ?? fallbackName
    const url = URL.createObjectURL(await response.blob())
    const a = document.createElement('a')
    a.href = url
    a.download = name
    a.click()
    URL.revokeObjectURL(url)
  },
}
