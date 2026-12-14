import { useMemo } from 'react'
import { EChart } from '../common/EChart'
import { columnFormat, formatValue } from '../common/format'
import type { WidgetProps } from '../common/types'

export function HeatmapWidget({ config, result }: WidgetProps) {
  const x = config.visual.xField ?? config.query?.dimensions[1] ?? ''
  const y = config.visual.yField ?? config.query?.dimensions[0] ?? ''
  const v = config.visual.valueField ?? config.query?.measures[0] ?? ''

  const option = useMemo(() => {
    const xs = [...new Set(result.rows.map((r) => String(r[x])))].sort()
    const ys = [...new Set(result.rows.map((r) => String(r[y])))].sort()
    const values = result.rows.map((r) => Number(r[v] ?? 0))
    return {
      tooltip: {
        position: 'top' as const,
        formatter: (params: unknown) => {
          const [xi, yi, value] = (params as { value: [number, number, number] }).value
          return `${ys[yi]} → ${xs[xi]}: ${formatValue(value, columnFormat(result.columns, v))}`
        },
      },
      grid: { left: 8, right: 90, top: 8, bottom: 8, containLabel: true },
      xAxis: { type: 'category' as const, data: xs, splitArea: { show: true } },
      yAxis: { type: 'category' as const, data: ys, splitArea: { show: true } },
      visualMap: { min: Math.min(0, ...values), max: Math.max(1, ...values), orient: 'vertical' as const, right: 0, top: 'middle', itemHeight: 100, calculable: true },
      series: [
        {
          type: 'heatmap' as const,
          data: result.rows.map((r) => [xs.indexOf(String(r[x])), ys.indexOf(String(r[y])), Number(r[v] ?? 0)]),
          label: { show: xs.length * ys.length <= 60 },
        },
      ],
    }
  }, [result, x, y, v])

  return <EChart option={option} />
}
