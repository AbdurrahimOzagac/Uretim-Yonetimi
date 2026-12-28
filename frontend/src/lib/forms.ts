import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'
import { z } from 'zod'
import { ApiError } from '../api/client.ts'

/** Yalnızca rakam kabul eder; "1.5" veya "1e3" gibi girişler sessizce dönüştürülmez. */
export const quantityField = z
  .string()
  .trim()
  .min(1, 'Miktar zorunludur.')
  .regex(/^\d+$/, 'Yalnızca rakam girin.')
  .transform(Number)
  .refine((value) => value >= 1 && value <= 1_000_000_000, '1 ile 1.000.000.000 arasında olmalıdır.')

export const codeField = z
  .string()
  .trim()
  .min(1, 'Kod zorunludur.')
  .max(50, 'En fazla 50 karakter olabilir.')
  .regex(/^[A-Za-z0-9][A-Za-z0-9._-]*$/, 'Yalnızca İngilizce harf, rakam, nokta, tire ve alt çizgi kullanın.')

export const optionalCode = codeField.or(z.string().trim().length(0))

export const nameField = z.string().trim().min(1, 'Ad zorunludur.').max(200, 'En fazla 200 karakter olabilir.')

export const optionalText = (max: number) => z.string().trim().max(max, `En fazla ${max} karakter olabilir.`)

/** Boş bırakılan tarih sunucuya null gider. */
export const optionalDay = z.string().transform((value) => value || null)

/** Seçim kutusundaki kayıt; seçilmediyse sunucuya null gider. */
export const optionalId = z.string().transform((value) => (value ? Number(value) : null))

/** Boş bırakılırsa 0 sayılır. */
export const optionalQuantity = z
  .string()
  .trim()
  .regex(/^\d*$/, 'Yalnızca rakam girin.')
  .transform(Number)
  .refine((value) => value <= 1_000_000_000, 'En fazla 1.000.000.000 olabilir.')

/** Sunucunun bulduğu hatayı ilgili alanın altına, alana ait değilse formun altına yazar. */
export function showServerError<T extends FieldValues>(error: unknown, fields: Path<T>[], setError: UseFormSetError<T>) {
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {}
  const known = fields.filter((field) => fieldErrors[field])
  for (const field of known) setError(field, { message: fieldErrors[field] })
  if (known.length === 0) {
    setError('root', { message: error instanceof Error ? error.message : 'Beklenmeyen bir hata oluştu.' })
  }
}

export const passwordField = z.string().min(8, 'En az 8 karakter olmalıdır.').max(128, 'En fazla 128 karakter olabilir.')
