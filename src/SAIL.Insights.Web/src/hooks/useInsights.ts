import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { insightsApi } from '../services/insightsApi'
import { useSessionStore } from '../stores/sessionStore'
import type { DashboardFilter, QueryRequest } from '../types'

/** Cache keys include the persona so switching users never shows another user's cached data. */
function useIdentityKey() {
  return useSessionStore((s) => s.devUser) ?? 'entra'
}

export function useMe() {
  const id = useIdentityKey()
  return useQuery({ queryKey: [id, 'me'], queryFn: insightsApi.me, retry: false })
}

export function useDatasets(appKey: string) {
  const id = useIdentityKey()
  return useQuery({ queryKey: [id, 'datasets', appKey], queryFn: () => insightsApi.datasets(appKey) })
}

export function useCatalogue(datasetKey: string | null | undefined) {
  const id = useIdentityKey()
  return useQuery({
    queryKey: [id, 'catalogue', datasetKey],
    queryFn: () => insightsApi.catalogue(datasetKey!),
    enabled: !!datasetKey,
  })
}

export function useQueryResult(query: QueryRequest | null | undefined, refreshSeconds?: number) {
  const id = useIdentityKey()
  return useQuery({
    queryKey: [id, 'query', query],
    queryFn: () => insightsApi.query(query!),
    enabled: !!query,
    placeholderData: keepPreviousData,
    refetchInterval: refreshSeconds ? refreshSeconds * 1000 : false,
    retry: (count, error) => !('status' in error) && count < 2,
  })
}

export function useReports(appKey: string) {
  const id = useIdentityKey()
  return useQuery({ queryKey: [id, 'reports', appKey], queryFn: () => insightsApi.reports(appKey) })
}

export function useReport(reportId: number) {
  const id = useIdentityKey()
  return useQuery({ queryKey: [id, 'report', reportId], queryFn: () => insightsApi.report(reportId) })
}

export function useDashboards(appKey: string) {
  const id = useIdentityKey()
  return useQuery({ queryKey: [id, 'dashboards', appKey], queryFn: () => insightsApi.dashboards(appKey) })
}

export function useDashboard(dashboardId: number | undefined) {
  const id = useIdentityKey()
  return useQuery({
    queryKey: [id, 'dashboard', dashboardId],
    queryFn: () => insightsApi.dashboard(dashboardId!),
    enabled: !!dashboardId,
  })
}

/** Applies common dashboard filters to a widget query of the same dataset. */
export function withDashboardFilters(query: QueryRequest | undefined, filters: DashboardFilter[]): QueryRequest | undefined {
  if (!query) return undefined
  const extra = filters
    .filter((f) => f.values.length > 0 && !query.filters.some((q) => q.field === f.field))
    .map(({ field, operator, values }) => ({ field, operator, values }))
  return { ...query, filters: [...query.filters, ...extra] }
}
