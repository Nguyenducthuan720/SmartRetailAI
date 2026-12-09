const ACCESS_KEY = 'smartretail.accessToken'
const REFRESH_KEY = 'smartretail.refreshToken'

export type AuthTokens = {
  tokenType: string
  accessToken: string
  expiresIn: number
  refreshToken: string
}

export const hasToken = () => Boolean(sessionStorage.getItem(ACCESS_KEY))

export function setTokens(tokens: AuthTokens) {
  sessionStorage.setItem(ACCESS_KEY, tokens.accessToken)
  sessionStorage.setItem(REFRESH_KEY, tokens.refreshToken)
}

export function clearTokens() {
  sessionStorage.removeItem(ACCESS_KEY)
  sessionStorage.removeItem(REFRESH_KEY)
}

export type ApiOptions = {
  tenantId?: string
  signal?: AbortSignal
}

export async function api<T>(path: string, body?: unknown, options?: ApiOptions): Promise<T> {
  const headers: Record<string, string> = {}
  const token = sessionStorage.getItem(ACCESS_KEY)
  if (token) headers['Authorization'] = 'Bearer ' + token
  if (options?.tenantId) headers['X-Tenant-Id'] = options.tenantId
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  const response = await fetch('/api/v1' + path, {
    method: body === undefined ? 'GET' : 'POST',
    signal: options?.signal,
    headers,
    body: body === undefined ? undefined : JSON.stringify(body)
  })
  if (!response.ok) {
    if (response.status === 401 && path !== '/auth/login') {
      clearTokens()
      window.dispatchEvent(new Event('session-ended'))
    }
    const error = await response.json().catch(() => ({}))
    throw new Error(
      error.detail ||
      error.message ||
      error.title ||
      (response.status === 429
        ? 'Bạn thử đăng nhập quá nhiều lần. Vui lòng thử lại sau.'
        : 'Không thể xử lý yêu cầu (' + response.status + ').')
    )
  }
  return response.status === 204 ? undefined as T : response.json()
}

export const message = (e: unknown) => e instanceof Error ? e.message : 'Không thể kết nối máy chủ.'
