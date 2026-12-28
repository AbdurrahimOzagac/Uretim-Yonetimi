/**
 * Zaman sıralı numara (UUID v7): yeni kayıtlar index'in hep sonuna eklenir, büyük tabloda yazma hızlı kalır.
 * crypto.randomUUID yalnızca HTTPS ve localhost'ta vardır; bu sürüm yerel ağdaki HTTP adresinde de çalışır.
 */
export function newUuid() {
  const bytes = crypto.getRandomValues(new Uint8Array(16))
  let time = Date.now()
  for (let i = 5; i >= 0; i--) {
    bytes[i] = time % 256
    time = Math.floor(time / 256)
  }
  bytes[6] = (bytes[6] & 0x0f) | 0x70
  bytes[8] = (bytes[8] & 0x3f) | 0x80
  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, '0')).join('')
  return [hex.slice(0, 8), hex.slice(8, 12), hex.slice(12, 16), hex.slice(16, 20), hex.slice(20)].join('-')
}
