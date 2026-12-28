export type SystemStatus = 'ok' | 'database-down' | 'api-down'

export async function getSystemStatus(): Promise<SystemStatus> {
  try {
    const response = await fetch('/api/health/ready')
    if (response.ok) return 'ok'
    // Backend, veritabanına ulaşamadığında 503 döner.
    return response.status === 503 ? 'database-down' : 'api-down'
  } catch {
    return 'api-down'
  }
}
