import { LogoutOutlined, SwapOutlined } from '@ant-design/icons'
import { Button, Flex, Layout, Space, Tag, Typography } from 'antd'
import { Link } from 'react-router-dom'
import { useMe } from '../hooks/useInsights'
import { authMode, msalInstance } from '../security/auth'
import { useSessionStore } from '../stores/sessionStore'

export function TopBar() {
  const me = useMe()
  const setDevUser = useSessionStore((s) => s.setDevUser)
  return (
    <Layout.Header style={{ background: '#0b2545', padding: '0 20px' }}>
      <Flex justify="space-between" align="center" style={{ height: '100%' }}>
        <Link to="/" style={{ color: 'white' }}>
          <Typography.Text style={{ color: 'white', fontSize: 18, fontWeight: 700 }}>SAIL Insights</Typography.Text>
          <Typography.Text style={{ color: '#9fb3c8', marginLeft: 12 }}>Ask. Analyse. Act.</Typography.Text>
        </Link>
        <Space>
          {me.data && (
            <>
              <Typography.Text style={{ color: 'white' }}>{me.data.user.displayName}</Typography.Text>
              <Tag color="geekblue">{me.data.user.roleCode}</Tag>
            </>
          )}
          {authMode === 'dev' ? (
            <Button size="small" icon={<SwapOutlined />} onClick={() => setDevUser(null)}>
              Switch persona
            </Button>
          ) : (
            <Button size="small" icon={<LogoutOutlined />} onClick={() => msalInstance?.logoutRedirect()}>
              Sign out
            </Button>
          )}
        </Space>
      </Flex>
    </Layout.Header>
  )
}
