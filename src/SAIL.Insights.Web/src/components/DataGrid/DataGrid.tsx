import { AllCommunityModule, ModuleRegistry, type ColDef, type CellClassParams } from 'ag-grid-community'
import { AgGridReact } from 'ag-grid-react'
import { useMemo } from 'react'
import type { ConditionalFormat, QueryResult, Row } from '../../types'
import { formatValue } from '../../widgets/common/format'

ModuleRegistry.registerModules([AllCommunityModule])

interface Props {
  result: QueryResult
  conditionalFormats?: ConditionalFormat[]
  height?: number | string
}

/** Report data grid (AG Grid Community) with business formatting and conditional formatting. */
export function DataGrid({ result, conditionalFormats = [], height = '100%' }: Props) {
  const columnDefs = useMemo<ColDef<Row>[]>(
    () =>
      result.columns.map((c) => {
        const rules = conditionalFormats.filter((f) => f.key === c.key)
        return {
          field: c.key,
          headerName: c.label,
          type: c.kind === 'measure' ? 'rightAligned' : undefined,
          filter: c.kind === 'measure' ? 'agNumberColumnFilter' : 'agTextColumnFilter',
          valueFormatter: c.kind === 'measure' ? (p) => formatValue(p.value, c.format) : undefined,
          cellStyle: rules.length
            ? (p: CellClassParams<Row>) => {
                const v = Number(p.value)
                const hit = rules.find((r) => (r.rule === 'negative' ? v < 0 : v > 0))
                return hit ? { color: hit.style === 'danger' ? '#cf1322' : '#389e0d', fontWeight: 600 } : null
              }
            : undefined,
        }
      }),
    [result.columns, conditionalFormats],
  )

  return (
    <div style={{ height, minHeight: 200, width: '100%' }}>
      <AgGridReact<Row>
        rowData={result.rows}
        columnDefs={columnDefs}
        defaultColDef={{ sortable: true, resizable: true, flex: 1, minWidth: 110 }}
        animateRows={false}
      />
    </div>
  )
}
