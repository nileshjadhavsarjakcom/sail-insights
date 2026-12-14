import { Empty, Segmented, Spin, Typography } from 'antd'
import { useState } from 'react'
import { DashboardView } from '../../components/DashboardBuilder/DashboardView'
import { useDashboard, useDashboards, useMe } from '../../hooks/useInsights'
import { useApp } from './context'

/** Standard management dashboards, rendered from their JSON definitions. */
export function OverviewPage({ mine = false }: { mine?: boolean }) {
  const { appKey } = useApp()
  const me = useMe()
  const list = useDashboards(appKey)
  const dashboards = (list.data ?? []).filter((d) => (mine ? !d.isStandard : d.isStandard))
  const [selected, setSelected] = useState<number>()
  const current = selected ?? dashboards[0]?.dashboardId
  const dashboard = useDashboard(current)

  if (list.isLoading) return <Spin />
  if (dashboards.length === 0)
    return <Empty description={mine ? 'You have no dashboards yet. Ask Jennifer and add a chart to start one.' : 'No standard dashboards yet.'} />

  return (
    <>
      {dashboards.length > 1 && (
        <Segmented
          style={{ marginBottom: 12 }}
          value={current}
          onChange={(v) => setSelected(Number(v))}
          options={dashboards.map((d) => ({ label: d.name, value: d.dashboardId }))}
        />
      )}
      {dashboard.data && (
        <>
          <Typography.Title level={4} style={{ marginTop: 0 }}>
            {dashboard.data.name}
          </Typography.Title>
          <DashboardView
            key={`${dashboard.data.dashboardId}-${me.data?.user.userPrincipalName}`}
            dashboard={dashboard.data}
            editable={dashboard.data.ownerUpn === me.data?.user.userPrincipalName}
          />
        </>
      )}
    </>
  )
}
