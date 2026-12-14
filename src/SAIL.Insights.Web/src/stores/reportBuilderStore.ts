import { create } from 'zustand'
import type { QueryFilter, QueryRequest, QuerySort } from '../types'

export type Zone = 'rows' | 'values' | 'filters'

interface ReportBuilderState {
  datasetKey: string | null
  rows: string[]
  values: string[]
  filters: QueryFilter[]
  sort: QuerySort[]
  limit: number
  setDataset: (datasetKey: string) => void
  addToZone: (zone: Zone, key: string) => void
  removeFromZone: (zone: Zone, key: string) => void
  setFilter: (filter: QueryFilter) => void
  setSort: (sort: QuerySort[]) => void
  setLimit: (limit: number) => void
  reset: () => void
  toQuery: () => QueryRequest | null
}

const empty = { rows: [], values: [], filters: [], sort: [], limit: 500 }

export const useReportBuilderStore = create<ReportBuilderState>()((set, get) => ({
  datasetKey: null,
  ...empty,
  setDataset: (datasetKey) => set({ datasetKey, ...empty }),
  addToZone: (zone, key) =>
    set((s) => {
      if (zone === 'filters') {
        return s.filters.some((f) => f.field === key) ? s : { filters: [...s.filters, { field: key, operator: 'in', values: [] }] }
      }
      return s[zone].includes(key) ? s : { [zone]: [...s[zone], key] }
    }),
  removeFromZone: (zone, key) =>
    set((s) =>
      zone === 'filters'
        ? { filters: s.filters.filter((f) => f.field !== key) }
        : { [zone]: s[zone].filter((k) => k !== key), sort: s.sort.filter((x) => x.key !== key) },
    ),
  setFilter: (filter) => set((s) => ({ filters: s.filters.map((f) => (f.field === filter.field ? filter : f)) })),
  setSort: (sort) => set({ sort }),
  setLimit: (limit) => set({ limit }),
  reset: () => set({ ...empty }),
  toQuery: () => {
    const s = get()
    if (!s.datasetKey || (s.rows.length === 0 && s.values.length === 0)) return null
    return {
      datasetKey: s.datasetKey,
      dimensions: s.rows,
      measures: s.values,
      // Filters without values are still being edited and are not sent.
      filters: s.filters.filter((f) => f.values.length > 0),
      sort: s.sort,
      limit: s.limit,
    }
  },
}))
