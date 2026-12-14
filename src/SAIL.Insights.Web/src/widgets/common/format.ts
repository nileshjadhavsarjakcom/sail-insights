import type { ResultColumn, ValueFormat } from '../../types'

const number = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 })

/** Indian business formatting: ₹1.25 Cr, ₹18.50 L. */
export function formatValue(value: unknown, format?: ValueFormat | null): string {
  if (value === null || value === undefined || value === '') return '-'
  const n = typeof value === 'number' ? value : Number(value)
  if (Number.isNaN(n)) return String(value)
  if (format === 'percent') return `${n.toFixed(2)}%`
  if (format === 'currency') {
    const sign = n < 0 ? '−' : ''
    const a = Math.abs(n)
    if (a >= 1e7) return `${sign}₹${(a / 1e7).toFixed(2)} Cr`
    if (a >= 1e5) return `${sign}₹${(a / 1e5).toFixed(2)} L`
    return `${sign}₹${number.format(a)}`
  }
  return number.format(n)
}

export function columnFormat(columns: ResultColumn[], key: string) {
  return columns.find((c) => c.key === key)?.format ?? undefined
}

export function columnLabel(columns: ResultColumn[], key: string) {
  return columns.find((c) => c.key === key)?.label ?? key
}
