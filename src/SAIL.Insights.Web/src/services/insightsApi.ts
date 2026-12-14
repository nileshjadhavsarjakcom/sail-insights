import type {
  AskResult,
  Catalogue,
  Dashboard,
  DashboardSummary,
  DatasetSummary,
  Me,
  QueryRequest,
  QueryResult,
  ReportDefinition,
  ReportDetail,
  ReportSummary,
  WidgetConfig,
  WidgetLayout,
  WidgetType,
} from '../types'
import { api } from './apiClient'

export const insightsApi = {
  me: () => api.get<Me>('/api/me'),

  datasets: (appKey: string) => api.get<DatasetSummary[]>(`/api/applications/${appKey}/datasets`),
  catalogue: (datasetKey: string) => api.get<Catalogue>(`/api/datasets/${datasetKey}`),

  query: (query: QueryRequest) => api.post<QueryResult>('/api/query', query),
  exportExcel: (title: string, query: QueryRequest) => api.download('/api/query/export', { title, query }, `${title}.xlsx`),

  reports: (appKey: string) => api.get<ReportSummary[]>(`/api/applications/${appKey}/reports`),
  report: (id: number) => api.get<ReportDetail>(`/api/reports/${id}`),
  saveReport: (name: string, description: string | undefined, definition: ReportDefinition) =>
    api.post<{ reportId: number }>('/api/reports', { name, description, definition }),

  dashboards: (appKey: string) => api.get<DashboardSummary[]>(`/api/applications/${appKey}/dashboards`),
  dashboard: (id: number) => api.get<Dashboard>(`/api/dashboards/${id}`),
  createDashboard: (applicationKey: string, name: string) =>
    api.post<{ dashboardId: number }>('/api/dashboards', { applicationKey, name }),
  addWidget: (dashboardId: number, widgetType: WidgetType, title: string, config: WidgetConfig, layout?: WidgetLayout) =>
    api.post<{ widgetId: number }>(`/api/dashboards/${dashboardId}/widgets`, { widgetType, title, config, layout }),
  saveLayout: (dashboardId: number, items: Array<WidgetLayout & { widgetId: number }>) =>
    api.put<void>(`/api/dashboards/${dashboardId}/layout`, items),

  ask: (question: string, applicationKey: string, datasetKey?: string, conversationId?: string) =>
    api.post<AskResult>('/api/ai/ask', { question, applicationKey, datasetKey, conversationId }),
}
