import { useMemo } from 'react'
import { EChart } from '../common/EChart'
import { columnFormat, formatValue } from '../common/format'
import type { WidgetProps } from '../common/types'

export function PieChartWidget({ config, result, onSelect }: WidgetProps) {
  const category = config.visual.categoryField ?? config.query?.dimensions[0] ?? ''
  const value = config.visual.valueField ?? config.query?.measures[0] ?? ''

  const option = useMemo(
    () => ({
      tooltip: { trigger: 'item' as const, valueFormatter: (v: unknown) => formatValue(v, columnFormat(result.columns, value)) },
      legend: { bottom: 0 },
      series: [
        {
          type: 'pie' as const,
          radius: ['45%', '72%'],
          center: ['50%', '45%'],
          label: { formatter: '{b}: {d}%' },
          data: result.rows.map((r) => ({ name: String(r[category] ?? ''), value: Number(r[value] ?? 0) })),
        },
      ],
    }),
    [result, category, value],
  )

  return <EChart option={option} onClick={(p) => onSelect?.(category, String(p.name))} />
}
