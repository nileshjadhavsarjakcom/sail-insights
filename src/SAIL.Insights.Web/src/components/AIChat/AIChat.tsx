import { RobotOutlined, SendOutlined, UserOutlined } from '@ant-design/icons'
import { Alert, App, Avatar, Button, Card, Collapse, Divider, Flex, Input, Select, Space, Tag, Typography } from 'antd'
import { useMemo, useRef, useState } from 'react'
import ReactMarkdownLite from './MarkdownLite'
import { useDashboards } from '../../hooks/useInsights'
import { insightsApi } from '../../services/insightsApi'
import { useSessionStore } from '../../stores/sessionStore'
import type { JenniferResponse, WidgetConfig } from '../../types'
import { dataWidgets } from '../../widgets/registry'

interface Turn {
  role: 'user' | 'jennifer'
  text: string
  response?: JenniferResponse
}

const examples = [
  'What is my booking volume this month?',
  'Show my top 10 customers by profitability',
  'Monthly revenue trend for India this year',
  'TEUs share by container size',
  'Average transit days by carrier',
]

/**
 * Ask Jennifer. Answers always come with the data, applied filters, data scope and calculation
 * basis. Jennifer only sees what the signed-in user is allowed to see.
 */
export function AIChat({ applicationKey }: { applicationKey: string }) {
  const [turns, setTurns] = useState<Turn[]>([])
  const [question, setQuestion] = useState('')
  const [busy, setBusy] = useState(false)
  const conversationId = useRef(crypto.randomUUID())
  const devUser = useSessionStore((s) => s.devUser)

  const ask = async (q: string) => {
    if (!q.trim() || busy) return
    setTurns((t) => [...t, { role: 'user', text: q }])
    setQuestion('')
    setBusy(true)
    try {
      const { response } = await insightsApi.ask(q, applicationKey, undefined, conversationId.current)
      setTurns((t) => [...t, { role: 'jennifer', text: response.answer, response }])
    } catch (e) {
      setTurns((t) => [...t, { role: 'jennifer', text: (e as Error).message }])
    } finally {
      setBusy(false)
    }
  }

  return (
    <Card title={<Space><RobotOutlined /> Ask Jennifer</Space>} extra={devUser && <Tag>{devUser}</Tag>}>
      {turns.length === 0 && (
        <Flex wrap gap={8} style={{ marginBottom: 16 }}>
          {examples.map((e) => (
            <Button key={e} size="small" onClick={() => ask(e)}>
              {e}
            </Button>
          ))}
        </Flex>
      )}
      {turns.length === 0 && <Typography.Text type="secondary">Ask a business question about the data you can access.</Typography.Text>}
      {turns.map((turn, i) => (
        <div key={i}>
          {i > 0 && <Divider style={{ margin: '12px 0' }} />}
          <Flex gap={12} align="flex-start">
            <Avatar icon={turn.role === 'user' ? <UserOutlined /> : <RobotOutlined />} style={{ background: turn.role === 'user' ? '#8c8c8c' : '#1677ff', flex: 'none' }} />
            <div style={{ flex: 1, minWidth: 0 }}>
              <Typography.Text strong>{turn.role === 'user' ? 'You' : 'Jennifer'}</Typography.Text>
              <div>{turn.response ? <JenniferAnswer response={turn.response} applicationKey={applicationKey} /> : <Typography.Text>{turn.text}</Typography.Text>}</div>
            </div>
          </Flex>
        </div>
      ))}
      <Space.Compact style={{ width: '100%', marginTop: 12 }}>
        <Input
          size="large"
          placeholder="e.g. Show my top 10 customers by TEUs this year"
          value={question}
          onChange={(e) => setQuestion(e.target.value)}
          onPressEnter={() => ask(question)}
          disabled={busy}
          maxLength={2000}
        />
        <Button size="large" type="primary" icon={<SendOutlined />} loading={busy} onClick={() => ask(question)} />
      </Space.Compact>
    </Card>
  )
}

function JenniferAnswer({ response, applicationKey }: { response: JenniferResponse; applicationKey: string }) {
  const plan = response.plan
  const config = useMemo<WidgetConfig | null>(
    () => (plan && response.result ? { query: { ...plan, sort: plan.sort }, visual: { series: plan.measures } } : null),
    [plan, response.result],
  )
  const Visual = plan ? dataWidgets[plan.visual] : undefined
  const dashboards = useDashboards(applicationKey)
  const myDashboards = dashboards.data?.filter((d) => !d.isStandard) ?? []
  const [target, setTarget] = useState<number | 'new'>()
  const { message } = App.useApp()

  const addToDashboard = async () => {
    if (!plan || !config) return
    try {
      let id = target === 'new' || target === undefined ? undefined : target
      if (!id) id = (await insightsApi.createDashboard(applicationKey, 'My Dashboard')).dashboardId
      await insightsApi.addWidget(id, plan.visual, plan.title ?? 'Jennifer insight', config)
      message.success('Added to dashboard')
      void dashboards.refetch()
    } catch (e) {
      message.error((e as Error).message)
    }
  }

  return (
    <Space orientation="vertical" style={{ width: '100%' }}>
      {response.outcome === 'denied' ? (
        <Alert type="warning" showIcon title={<ReactMarkdownLite text={response.answer} />} />
      ) : (
        <Typography.Paragraph style={{ marginBottom: 0 }}>
          <ReactMarkdownLite text={response.answer} />
        </Typography.Paragraph>
      )}

      {Visual && config && response.result && (
        <div style={{ height: plan?.visual === 'kpi' ? 110 : 320, border: '1px solid #f0f0f0', borderRadius: 8, padding: 8 }}>
          <Visual config={config} result={response.result} />
        </div>
      )}

      {response.references && (
        <Collapse
          size="small"
          items={[
            {
              key: 'refs',
              label: 'Data references, filters and calculation basis',
              children: (
                <Space orientation="vertical" size={4}>
                  <span>Dataset: <b>{response.references.dataset}</b></span>
                  <span>Filters: {response.references.filters.length ? response.references.filters.join('; ') : 'none'}</span>
                  <span>Your data scope: {response.references.security.length ? response.references.security.join('; ') : 'all data'}</span>
                  {response.references.calculations.map((c) => (
                    <span key={c.key}>
                      <b>{c.label}</b>: {c.definition}
                      {c.approvedBy ? ` (approved by ${c.approvedBy})` : ''}
                    </span>
                  ))}
                  <Typography.Text type="secondary">Planner: {response.planner}</Typography.Text>
                </Space>
              ),
            },
          ]}
        />
      )}

      {response.outcome === 'answered' && config && (
        <Flex gap={8} wrap>
          <Select
            size="small"
            style={{ minWidth: 200 }}
            placeholder="Add to dashboard…"
            value={target}
            onChange={setTarget}
            options={[...myDashboards.map((d) => ({ label: d.name, value: d.dashboardId })), { label: '+ New "My Dashboard"', value: 'new' as const }]}
          />
          <Button size="small" type="primary" onClick={addToDashboard} disabled={target === undefined}>
            Add to Dashboard
          </Button>
        </Flex>
      )}
    </Space>
  )
}
