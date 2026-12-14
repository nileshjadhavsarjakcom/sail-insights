import { Table } from 'antd'
import { useMemo } from 'react'
import { columnFormat, formatValue } from '../common/format'
import type { WidgetProps } from '../common/types'

/**
 * Lightweight pivot: first dimension as rows, second as columns, first measure as values.
 * (AG Grid's built-in pivoting is an Enterprise feature; swap in if licensed.)
 */
export function PivotTableWidget({ config, result }: WidgetProps) {
  const [rowKey, colKey] = config.query?.dimensions ?? []
  const measure = config.visual.valueField ?? config.query?.measures[0] ?? ''

  const { columns, data } = useMemo(() => {
    const cols = [...new Set(result.rows.map((r) => String(r[colKey] ?? '')))].sort()
    const byRow = new Map<string, Record<string, number>>()
    for (const r of result.rows) {
      const k = String(r[rowKey] ?? '')
      const entry = byRow.get(k) ?? {}
      entry[String(r[colKey] ?? '')] = Number(r[measure] ?? 0)
      byRow.set(k, entry)
    }
    const fmt = columnFormat(result.columns, measure)
    return {
      columns: [
        { title: result.columns.find((c) => c.key === rowKey)?.label ?? rowKey, dataIndex: '__row', fixed: 'left' as const },
        ...cols.map((c) => ({ title: c, dataIndex: c, align: 'right' as const, render: (v: number) => formatValue(v, fmt) })),
      ],
      data: [...byRow.entries()].map(([k, v]) => ({ key: k, __row: k, ...v })),
    }
  }, [result, rowKey, colKey, measure])

  return <Table size="small" columns={columns} dataSource={data} pagination={false} scroll={{ x: true, y: 300 }} />
}
