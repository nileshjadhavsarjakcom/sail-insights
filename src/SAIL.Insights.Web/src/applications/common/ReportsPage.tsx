import { Card, Empty, Flex, Spin, Tag, Typography } from 'antd'
import { Link } from 'react-router-dom'
import { useMe, useReports } from '../../hooks/useInsights'
import { useApp } from './context'

export type ReportScope = 'standard' | 'mine' | 'shared'

const titles: Record<ReportScope, string> = { standard: 'Standard Reports', mine: 'My Reports', shared: 'Shared With Me' }

export function ReportsPage({ scope }: { scope: ReportScope }) {
  const { appKey } = useApp()
  const me = useMe()
  const reports = useReports(appKey)
  const upn = me.data?.user.userPrincipalName
  const items = (reports.data ?? []).filter((r) =>
    scope === 'standard' ? r.isStandard : scope === 'mine' ? !r.isStandard && r.ownerUpn === upn : !r.isStandard && r.ownerUpn !== upn,
  )

  return (
    <Card title={titles[scope]}>
      {reports.isLoading && <Spin />}
      {!reports.isLoading && items.length === 0 && (
        <Empty description={scope === 'mine' ? 'Build a report in the Report Builder and save it here.' : 'Nothing here yet.'} />
      )}
      <Flex vertical gap={12}>
        {items.map((r) => (
          <Flex key={r.reportId} justify="space-between" align="center" style={{ borderBottom: '1px solid #f0f0f0', paddingBottom: 12 }}>
            <div>
              <Link to={`/app/${appKey}/reports/${r.reportId}`} style={{ fontWeight: 600 }}>
                {r.name}
              </Link>
              <div>
                <Typography.Text type="secondary">{r.description}</Typography.Text>
              </div>
            </div>
            <span>
              {r.isStandard && <Tag color="gold">Standard</Tag>}
              <Typography.Text type="secondary">{r.ownerUpn}</Typography.Text>
            </span>
          </Flex>
        ))}
      </Flex>
    </Card>
  )
}
