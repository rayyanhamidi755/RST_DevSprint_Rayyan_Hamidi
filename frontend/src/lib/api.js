const API_BASE = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5194/api'

export async function api(path, options = {}) {
  const token = localStorage.getItem('examsphere.token')
  const headers = { ...(options.body ? { 'Content-Type': 'application/json' } : {}), ...options.headers }
  if (token) headers.Authorization = `Bearer ${token}`

  const response = await fetch(`${API_BASE}${path}`, { ...options, headers })
  if (response.status === 204) return null

  const contentType = response.headers.get('content-type') || ''
  const payload = contentType.includes('application/json') || contentType.includes('problem+json')
    ? await response.json()
    : await response.text()

  if (!response.ok) {
    if (response.status === 401) {
      localStorage.removeItem('examsphere.token')
      localStorage.removeItem('examsphere.user')
      window.dispatchEvent(new Event('examsphere:unauthorized'))
    }
    throw new Error(payload?.detail || payload?.message || payload || `Request failed (${response.status})`)
  }
  return payload
}

export const post = (path, body) => api(path, { method: 'POST', body: JSON.stringify(body) })
export const put = (path, body) => api(path, { method: 'PUT', body: JSON.stringify(body) })
export const patch = (path, body) => api(path, { method: 'PATCH', body: JSON.stringify(body) })
