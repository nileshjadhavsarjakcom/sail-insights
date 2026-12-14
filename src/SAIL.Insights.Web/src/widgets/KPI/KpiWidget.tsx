import { Statistic } from 'antd'
import { columnFormat, columnLabel, formatValue } from '../common/format'
import type { WidgetProps } from '../common/types'

export function KpiWidget({ config, result }: WidgetProps) {
  const key = config.visual.measure ?? config.query?.measures[0] ?? ''
  const value = result.rows[0]?.[key]
  return (
    <div style={{ display: 'flex', alignItems: 'center', height: '100%' }}>
      <Statistic
        title={columnLabel(result.columns, key)}
        value={formatValue(value, columnFormat(result.columns, key))}
        styles={{ content: { fontSize: 28, fontWeight: 600 } }}
      />
    </div>
  )
}
