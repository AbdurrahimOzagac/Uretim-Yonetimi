/** Kullanıcıya gösterilebilecek mesajı taşıyan hata. Sunucuya ulaşılamadıysa status 0'dır. */
export class ApiError extends Error {
  status: number
  fieldErrors: Record<string, string>

  constructor(message: string, status: number, fieldErrors: Record<string, string> = {}) {
    super(message)
    this.status = status
    this.fieldErrors = fieldErrors
  }
}

/** Oturum bitince çağrılır; giriş ekranını açan main.tsx'tir. */
let onUnauthorized = () => {}
export const setUnauthorizedHandler = (handler: () => void) => {
  onUnauthorized = handler
}

type Params = Record<string, string | number | boolean | undefined>

export const api = {
  get: <T>(path: string, params?: Params) => request<T>('GET', path + toQuery(params)),
  post: <T>(path: string, body?: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body: unknown) => request<T>('PUT', path, body),
  delete: (path: string) => request<void>('DELETE', path),
}

async function request<T>(method: string, path: string, body?: unknown): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError('Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.', 0)
  }
  if (response.status === 401 && path !== '/auth/login') onUnauthorized()
  if (!response.ok) throw await toApiError(response)
  // Döndürecek bilgi yoksa sunucu 204 verir.
  return response.status === 204 ? (undefined as T) : response.json()
}

async function toApiError(response: Response) {
  if (response.status >= 500) {
    return new ApiError('Sunucuda bir sorun oluştu. Biraz sonra tekrar deneyin.', response.status)
  }
  const problem = await response.json().catch(() => null)
  const fieldErrors: Record<string, string> = {}
  for (const [name, messages] of Object.entries((problem?.errors ?? {}) as Record<string, string[]>)) {
    // Sunucu "StockCode" der, formdaki alan "stockCode"dur.
    fieldErrors[name.charAt(0).toLowerCase() + name.slice(1)] = messages[0]
  }
  return new ApiError(problem?.detail ?? (response.status === 404 ? 'Kayıt bulunamadı.' : 'Gönderilen bilgiler geçersiz.'), response.status, fieldErrors)
}

function toQuery(params: Params = {}) {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') query.set(key, String(value))
  }
  return query.size > 0 ? `?${query}` : ''
}
