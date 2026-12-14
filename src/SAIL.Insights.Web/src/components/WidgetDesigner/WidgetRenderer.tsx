import { LockOutlined } from '@ant-design/icons'
import { Alert, Empty, Flex, Spin, Tooltip, Typography } from 'antd'
import { useQueryResult } from '../../hooks/useInsights'
import { ApiError } from '../../services/apiClient'
import type { QueryRequest, WidgetConfig, WidgetType } from '../../types'
import { AIInsightsWidget } from '../../widgets/AIInsights/AIInsightsWidget'
import { dataWidgets } from '../../widgets/registry'

interface Props {
  widgetType: WidgetType
  config: WidgetConfig
  /** Widget query with dashboard filters already applied. */
  query?: QueryRequest
  applicationKey: string
  onSelect?: (field: string, value: string) => void
}

/** Renders any widget from its JSON configuration. Data comes from /api/query under the viewer's security. */
export function WidgetRenderer({ widgetType, config, query, applicationKey, onSelect }: Props) {
  const Component = dataWidgets[widgetType]
  const { data, error, isLoading } = useQueryResult(Component ? query : null, config.refreshSeconds)

  if (widgetType === 'text') return <Typography.Paragraph>{config.visual.text}</Typography.Paragraph>
  if (widgetType === 'aiInsights') return <AIInsightsWidget config={config} applicationKey={applicationKey} />
  if (!Component) return <Alert type="info" title={`Widget type '${widgetType}' is not available yet.`} />

  if (error instanceof ApiError && error.isForbidden) {
    return (
      <Tooltip title={error.message}>
        <Flex vertical align="center" justify="center" gap={4} style={{ height: '100%', color: '#ad6800' }}>
          <LockOutlined style={{ fontSize: 22 }} />
          <Typography.Text type="secondary">Not included in your access</Typography.Text>
        </Flex>
      </Tooltip>
    )
  }
  if (error) return <Alert type="error" title={error.message} />
  if (isLoading || !data) return <Spin style={{ margin: 'auto' }} />
  if (data.rows.length === 0) return <Empty description="No data within your access" image={Empty.PRESENTED_IMAGE_SIMPLE} />

  return <Component config={config} result={data} onSelect={onSelect} />
}
