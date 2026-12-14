import {
  AlertOutlined,
  AppstoreOutlined,
  BarChartOutlined,
  BuildOutlined,
  DatabaseOutlined,
  FileTextOutlined,
  MailOutlined,
  RobotOutlined,
  ShareAltOutlined,
  StarOutlined,
} from '@ant-design/icons'
import { Layout, Menu, Result, Spin } from 'antd'
import { Link, Outlet, useLocation, useParams } from 'react-router-dom'
import { getModule } from '../applications/registry'
import { useMe } from '../hooks/useInsights'
import { TopBar } from './TopBar'

const nav = [
  { key: '', icon: <AppstoreOutlined />, label: 'Overview' },
  { key: 'dashboards', icon: <BarChartOutlined />, label: 'My Dashboards' },
  { key: 'reports/standard', icon: <StarOutlined />, label: 'Standard Reports' },
  { key: 'reports/mine', icon: <FileTextOutlined />, label: 'My Reports' },
  { key: 'builder', icon: <BuildOutlined />, label: 'Report Builder' },
  { key: 'datasets', icon: <DatabaseOutlined />, label: 'Datasets' },
  { key: 'ask', icon: <RobotOutlined />, label: 'Ask Jennifer' },
  { key: 'alerts', icon: <AlertOutlined />, label: 'Alerts' },
  { key: 'subscriptions', icon: <MailOutlined />, label: 'Subscriptions' },
  { key: 'reports/shared', icon: <ShareAltOutlined />, label: 'Shared With Me' },
]

/** Navigation shared by every module application (Section 3 of the concept). */
export function AppShell() {
  const { appKey = '' } = useParams()
  const location = useLocation()
  const me = useMe()
  const module = getModule(appKey)
  const app = me.data?.applications.find((a) => a.applicationKey === appKey)
  const sub = location.pathname.replace(`/app/${appKey}`, '').replace(/^\//, '')
  const selected = nav.filter((n) => n.key && sub.startsWith(n.key)).sort((a, b) => b.key.length - a.key.length)[0]?.key ?? ''

  if (me.isLoading) return <Spin fullscreen />
  if (!app) {
    return (
      <Layout style={{ minHeight: '100vh' }}>
        <TopBar />
        <Result status="403" title="No access" subTitle="This application has not been assigned to you." extra={<Link to="/">Back to applications</Link>} />
      </Layout>
    )
  }

  return (
    <Layout style={{ minHeight: '100vh' }}>
      <TopBar />
      <Layout>
        <Layout.Sider width={230} theme="light" breakpoint="lg" collapsedWidth={0}>
          <div style={{ padding: '16px 20px', fontWeight: 600, borderLeft: `4px solid ${module.accent}` }}>
            {module.emoji} {app.name}
          </div>
          <Menu
            mode="inline"
            selectedKeys={[selected]}
            items={nav.map((n) => ({ key: n.key, icon: n.icon, label: <Link to={`/app/${appKey}/${n.key}`}>{n.label}</Link> }))}
          />
        </Layout.Sider>
        <Layout.Content style={{ padding: 20, background: '#f5f7fb' }}>
          <Outlet context={{ app }} />
        </Layout.Content>
      </Layout>
    </Layout>
  )
}
