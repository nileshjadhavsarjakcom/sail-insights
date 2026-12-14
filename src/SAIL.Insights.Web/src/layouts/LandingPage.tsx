import { RobotOutlined } from '@ant-design/icons'
import { Alert, Button, Card, Col, Empty, Layout, Row, Spin, Typography } from 'antd'
import { Link, useNavigate } from 'react-router-dom'
import { getModule } from '../applications/registry'
import { useMe } from '../hooks/useInsights'
import { TopBar } from './TopBar'

/** After login, users see only the applications assigned to them. */
export function LandingPage() {
  const me = useMe()
  const navigate = useNavigate()

  return (
    <Layout style={{ minHeight: '100vh' }}>
      <TopBar />
      <Layout.Content style={{ padding: 32, background: '#f5f7fb' }}>
        <Typography.Title level={3}>Your applications</Typography.Title>
        {me.isLoading && <Spin />}
        {me.error && <Alert type="error" showIcon title={(me.error as Error).message} />}
        {me.data && me.data.applications.length === 0 && <Empty description="No applications have been assigned to you yet." />}
        <Row gutter={[16, 16]}>
          {me.data?.applications.map((a) => {
            const m = getModule(a.applicationKey)
            return (
              <Col key={a.applicationKey} xs={24} sm={12} lg={8}>
                <Card
                  hoverable
                  style={{ borderTop: `4px solid ${m.accent}` }}
                  onClick={() => navigate(`/app/${a.applicationKey}`)}
                  actions={
                    a.canUseAI
                      ? [
                          <Link key="ask" to={`/app/${a.applicationKey}/ask`} onClick={(e) => e.stopPropagation()}>
                            <Button type="link" icon={<RobotOutlined />}>
                              Ask Jennifer
                            </Button>
                          </Link>,
                        ]
                      : undefined
                  }
                >
                  <Card.Meta title={`${m.emoji} ${a.name}`} description={a.description ?? m.tagline} />
                </Card>
              </Col>
            )
          })}
        </Row>
      </Layout.Content>
    </Layout>
  )
}
