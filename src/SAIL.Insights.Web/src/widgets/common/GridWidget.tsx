import { DataGrid } from '../../components/DataGrid/DataGrid'
import type { WidgetProps } from './types'

export function GridWidget({ result }: WidgetProps) {
  return <DataGrid result={result} />
}
