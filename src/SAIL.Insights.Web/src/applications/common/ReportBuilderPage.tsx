import { ReportBuilder } from '../../components/ReportBuilder/ReportBuilder'
import { useApp } from './context'

export function ReportBuilderPage() {
  const { appKey } = useApp()
  return <ReportBuilder key={appKey} applicationKey={appKey} />
}
