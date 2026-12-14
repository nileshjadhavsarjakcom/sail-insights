import type { QueryResult, WidgetConfig } from '../../types'

export interface WidgetProps {
  config: WidgetConfig
  result: QueryResult
  /** Cross-filtering / drill-down: a widget reports the value the user clicked. */
  onSelect?: (field: string, value: string) => void
}
