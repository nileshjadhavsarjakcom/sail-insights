import { useMemo } from 'react'
import { EChart } from '../common/EChart'
import { columnFormat, columnLabel, formatValue } from '../common/format'
import type { WidgetProps } from '../common/types'

export function LineChartWidget({ config, result, onSelect }: WidgetProps) {
  const x = config.visual.xField ?? config.query?.dimensions[0] ?? ''
  const series = useMemo(() => config.visual.series ?? config.query?.measures ?? [], [config])

  const option = useMemo(
    () => ({
      tooltip: { trigger: 'axis' as const },
      legend: series.length > 1 ? {} : undefined,
      grid: { left: 8, right: 16, top: series.length > 1 ? 32 : 12, bottom: 8, containLabel: true },
      xAxis: { type: 'category' as const, data: result.rows.map((r) => String(r[x] ?? '')) },
      yAxis: { type: 'value' as const, axisLabel: { formatter: (v: number) => formatValue(v, columnFormat(result.columns, series[0])) } },
      series: series.map((s) => ({
        name: columnLabel(result.columns, s),
        type: 'line' as const,
        smooth: true,
        areaStyle: { opacity: 0.08 },
        data: result.rows.map((r) => Number(r[s] ?? 0)),
      })),
    }),
    [result, x, series],
  )

  return <EChart option={option} onClick={(p) => onSelect?.(x, String(p.name))} />
}
