// Contracts shared with the .NET API (camelCase JSON).

export type FilterOperator = 'eq' | 'neq' | 'in' | 'notIn' | 'gt' | 'gte' | 'lt' | 'lte' | 'between' | 'contains'

export interface QueryFilter {
  field: string
  operator: FilterOperator
  values: string[]
}

export interface QuerySort {
  key: string
  direction: 'asc' | 'desc'
}

/** The only query shape the platform accepts. It never contains SQL. */
export interface QueryRequest {
  datasetKey: string
  dimensions: string[]
  measures: string[]
  filters: QueryFilter[]
  sort?: QuerySort[]
  limit?: number
}

export type ValueFormat = 'number' | 'currency' | 'percent'

export interface ResultColumn {
  key: string
  label: string
  kind: 'dimension' | 'measure'
  dataType: 'string' | 'number' | 'date'
  format?: ValueFormat | null
}

export interface MeasureReference {
  key: string
  label: string
  definition: string
  approvedBy?: string | null
}

export type Row = Record<string, string | number | null>

export interface QueryResult {
  columns: ResultColumn[]
  rows: Row[]
  rowCount: number
  truncated: boolean
  security: { rowFilters: string[]; restrictedKeys: string[] }
  appliedFilters: QueryFilter[]
  measureDefinitions: MeasureReference[]
  executedAt: string
  fromCache: boolean
}

export interface CatalogueField {
  key: string
  label: string
  dataType: 'string' | 'number' | 'date'
  synonyms: string[]
  description?: string | null
}

export interface CatalogueMeasure {
  key: string
  label: string
  format: ValueFormat
  definition: string
  synonyms: string[]
  approvedBy?: string | null
}

export interface Catalogue {
  datasetKey: string
  name: string
  description?: string | null
  applicationKey: string
  defaultDateFieldKey?: string | null
  fields: CatalogueField[]
  measures: CatalogueMeasure[]
  restricted: string[]
  permissions: { canExport: boolean; canShare: boolean; canUseAI: boolean; rowFilters: string[] }
}

export interface DatasetSummary {
  datasetKey: string
  name: string
  description?: string | null
}

export interface UserProfile {
  userPrincipalName: string
  displayName: string
  roleCode: string
  department?: string | null
}

export interface AssignedApplication {
  applicationKey: string
  name: string
  description?: string | null
  icon?: string | null
  canExport: boolean
  canShare: boolean
  canUseAI: boolean
}

export interface Me {
  user: UserProfile
  applications: AssignedApplication[]
}

// ---------------------------------------------------------------- Metadata-driven reports & dashboards

export interface ConditionalFormat {
  key: string
  rule: 'negative' | 'positive'
  style: 'danger' | 'success'
}

export interface ReportDefinition {
  query: QueryRequest
  display: { type: 'grid'; conditionalFormats?: ConditionalFormat[] }
}

export interface ReportSummary {
  reportId: number
  applicationKey: string
  datasetKey: string
  name: string
  description?: string | null
  ownerUpn: string
  isStandard: boolean
  modifiedOn: string
}

export interface ReportDetail extends Omit<ReportSummary, 'modifiedOn'> {
  definition: ReportDefinition
}

export type WidgetType = 'kpi' | 'bar' | 'line' | 'pie' | 'grid' | 'heatmap' | 'pivot' | 'aiInsights' | 'text'

export interface WidgetVisual {
  measure?: string
  xField?: string
  yField?: string
  categoryField?: string
  valueField?: string
  series?: string[]
  horizontal?: boolean
  text?: string
  question?: string
}

export interface WidgetConfig {
  query?: QueryRequest
  visual: WidgetVisual
  refreshSeconds?: number
}

export interface WidgetLayout {
  x: number
  y: number
  w: number
  h: number
}

export interface Widget {
  widgetId: number
  widgetType: WidgetType
  title: string
  config: WidgetConfig
  layout: WidgetLayout
}

export interface DashboardFilter extends QueryFilter {
  label: string
}

export interface DashboardSummary {
  dashboardId: number
  applicationKey: string
  name: string
  description?: string | null
  ownerUpn: string
  isStandard: boolean
}

export interface Dashboard extends DashboardSummary {
  filters: DashboardFilter[]
  widgets: Widget[]
}

// ---------------------------------------------------------------- Jennifer

export interface QueryPlan extends Omit<QueryRequest, 'sort'> {
  intent: 'query' | 'clarify' | 'unsupported'
  sort: QuerySort[]
  visual: 'kpi' | 'bar' | 'line' | 'pie' | 'grid'
  title?: string | null
  clarification?: string | null
}

export interface JenniferResponse {
  outcome: 'answered' | 'clarify' | 'denied' | 'error'
  answer: string
  plan?: QueryPlan | null
  result?: QueryResult | null
  references?: {
    dataset: string
    filters: string[]
    security: string[]
    calculations: MeasureReference[]
  } | null
  suggestedActions: string[]
  planner: string
}

export interface AskResult {
  logId?: number | null
  response: JenniferResponse
}
