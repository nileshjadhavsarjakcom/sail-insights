import { Select, Space } from 'antd'
import { useQueryResult } from '../../hooks/useInsights'
import type { QueryFilter } from '../../types'

interface Props {
  datasetKey: string
  filter: QueryFilter
  label: string
  onChange: (filter: QueryFilter) => void
}

/**
 * Multi-select filter whose options are the distinct values the user is allowed to see
 * (fetched through the same secured query endpoint).
 */
export function FilterBuilder({ datasetKey, filter, label, onChange }: Props) {
  const { data, isLoading } = useQueryResult({ datasetKey, dimensions: [filter.field], measures: [], filters: [], limit: 500 })
  const options = (data?.rows ?? []).map((r) => ({ label: String(r[filter.field]), value: String(r[filter.field]) }))

  return (
    <Space orientation="vertical" size={2} style={{ minWidth: 200 }}>
      <span style={{ fontSize: 12, color: '#667085' }}>{label}</span>
      <Select
        mode="multiple"
        allowClear
        loading={isLoading}
        placeholder="All"
        style={{ width: '100%' }}
        value={filter.values}
        options={options}
        onChange={(values) => onChange({ ...filter, operator: 'in', values })}
        maxTagCount="responsive"
      />
    </Space>
  )
}
