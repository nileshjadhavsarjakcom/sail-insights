import type { ComponentType } from 'react'
import type { WidgetType } from '../types'
import { BarChartWidget } from './BarChart/BarChartWidget'
import { GridWidget } from './common/GridWidget'
import type { WidgetProps } from './common/types'
import { HeatmapWidget } from './Heatmap/HeatmapWidget'
import { KpiWidget } from './KPI/KpiWidget'
import { LineChartWidget } from './LineChart/LineChartWidget'
import { PieChartWidget } from './PieChart/PieChartWidget'
import { PivotTableWidget } from './PivotTable/PivotTableWidget'

/**
 * Widget type -> renderer. Adding a widget type means adding an entry here; dashboards
 * reference widget types by name in their JSON configuration.
 */
export const dataWidgets: Partial<Record<WidgetType, ComponentType<WidgetProps>>> = {
  kpi: KpiWidget,
  bar: BarChartWidget,
  line: LineChartWidget,
  pie: PieChartWidget,
  heatmap: HeatmapWidget,
  pivot: PivotTableWidget,
  grid: GridWidget,
}

export const widgetCatalog: Array<{ type: WidgetType; label: string }> = [
  { type: 'kpi', label: 'KPI Card' },
  { type: 'bar', label: 'Bar Chart' },
  { type: 'line', label: 'Line Chart' },
  { type: 'pie', label: 'Pie / Donut Chart' },
  { type: 'heatmap', label: 'Heatmap' },
  { type: 'pivot', label: 'Pivot Table' },
  { type: 'grid', label: 'Data Grid' },
  { type: 'aiInsights', label: 'AI Insights' },
  { type: 'text', label: 'Text' },
]
