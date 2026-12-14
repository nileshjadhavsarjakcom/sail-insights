import { BulbOutlined } from '@ant-design/icons'
import { Alert, Spin, Typography } from 'antd'
import { useQuery } from '@tanstack/react-query'
import { insightsApi } from '../../services/insightsApi'
import type { WidgetConfig } from '../../types'

/** Asks Jennifer a configured question and shows the answer; runs under the viewer's security. */
export function AIInsightsWidget({ config, applicationKey }: { config: WidgetConfig; applicationKey: string }) {
  const question = config.visual.question ?? 'What is my booking volume this month?'
  const { data, isLoading, error } = useQuery({
    queryKey: ['ai-insight', applicationKey, question],
    queryFn: () => insightsApi.ask(question, applicationKey),
    staleTime: 15 * 60 * 1000,
  })
  if (isLoading) return <Spin />
  if (error) return <Alert type="warning" title="Jennifer is unavailable." />
  return (
    <Typography.Paragraph>
      <BulbOutlined style={{ color: '#faad14', marginRight: 8 }} />
      {data?.response.answer}
    </Typography.Paragraph>
  )
}
