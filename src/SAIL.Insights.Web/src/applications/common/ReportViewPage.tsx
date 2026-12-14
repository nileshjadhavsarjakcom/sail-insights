import { DownloadOutlined } from '@ant-design/icons'
import { Alert, App, Button, Card, Result, Space, Spin, Tag, Typography } from 'antd'
import { useParams } from 'react-router-dom'
import { DataGrid } from '../../components/DataGrid/DataGrid'
import { useQueryResult, useReport } from '../../hooks/useInsights'
import { ApiError } from '../../services/apiClient'
import { insightsApi } from '../../services/insightsApi'
import { useApp } from './context'

/** Renders a saved report from its JSON definition, filtered by the viewer's own security. */
export function ReportViewPage() {
  const { reportId } = useParams()
  const { app } = useApp()
  const { message } = App.useApp()
  const report = useReport(Number(reportId))
  const result = useQueryResult(report.data?.definition.query)

  if (report.isLoading) return <Spin />
  if (report.error) return <Result status="403" subTitle={(report.error as Error).message} />
  const def = report.data!.definition

  return (
    <Card
      title={report.data!.name}
      extra={
        <Button
          icon={<DownloadOutlined />}
          disabled={!app.canExport}
          title={app.canExport ? undefined : 'Your access does not include downloads'}
          onClick={() => insightsApi.exportExcel(report.data!.name, def.query).catch((e: Error) => message.error(e.message))}
        >
          Excel
        </Button>
      }
    >
      <Typography.Paragraph type="secondary">{report.data!.description}</Typography.Paragraph>
      {result.error instanceof ApiError && result.error.isForbidden ? (
        <Alert type="warning" showIcon title="This report uses data outside your access" description={result.error.message} />
      ) : result.error ? (
        <Alert type="error" title={(result.error as Error).message} />
      ) : !result.data ? (
        <Spin />
      ) : (
        <Space orientation="vertical" style={{ width: '100%' }}>
          <Space wrap>
            {def.query.filters.map((f) => (
              <Tag key={f.field}>
                {f.field}: {f.values.join(', ')}
              </Tag>
            ))}
            {result.data.security.rowFilters.map((f) => (
              <Tag key={f} color="purple">
                Scope: {f}
              </Tag>
            ))}
          </Space>
          <DataGrid result={result.data} height={520} conditionalFormats={def.display.conditionalFormats} />
        </Space>
      )}
    </Card>
  )
}
