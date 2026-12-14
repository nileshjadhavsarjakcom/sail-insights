import { useMemo } from 'react'
import { EChart } from '../common/EChart'
import { columnFormat, columnLabel, formatValue } from '../common/format'
import type { WidgetProps } from '../common/types'

export function BarChartWidget({ config, result, onSelect }: WidgetProps) {
  const x = config.visual.xField ?? config.query?.dimensions[0] ?? ''
  const series = useMemo(() => config.visual.series ?? config.query?.measures ?? [], [config])
  const horizontal = !!config.visual.horizontal

  const option = useMemo(() => {
    const categories = result.rows.map((r) => String(r[x] ?? ''))
    const categoryAxis = { type: 'category' as const, data: horizontal ? [...categories].reverse() : categories, axisLabel: { width: 110, overflow: 'truncate' as const } }
    const valueAxis = { type: 'value' as const, axisLabel: { formatter: (v: number) => formatValue(v, columnFormat(result.columns, series[0])) } }
    return {
      tooltip: { trigger: 'axis' as const },
      legend: series.length > 1 ? {} : undefined,
      grid: { left: 8, right: 16, top: series.length > 1 ? 32 : 12, bottom: 8, containLabel: true },
      xAxis: horizontal ? valueAxis : categoryAxis,
      yAxis: horizontal ? categoryAxis : valueAxis,
      series: series.map((s) => {
        const data = result.rows.map((r) => Number(r[s] ?? 0))
        return { name: columnLabel(result.columns, s), type: 'bar' as const, data: horizontal ? data.reverse() : data }
      }),
    }
  }, [result, x, series, horizontal])

  return <EChart option={option} onClick={(p) => onSelect?.(x, String(p.name))} />
}
