import { MsalProvider, useIsAuthenticated, useMsal } from '@azure/msal-react'
import { Button, Card, Flex, Radio, Space, Typography } from 'antd'
import type { ReactNode } from 'react'
import { useSessionStore } from '../stores/sessionStore'
import { authMode, devPersonas, loginRequest, msalInstance } from './auth'

function EntraGate({ children }: { children: ReactNode }) {
  const isAuthenticated = useIsAuthenticated()
  const { instance } = useMsal()
  if (isAuthenticated) return <>{children}</>
  return (
    <Flex justify="center" align="center" style={{ minHeight: '100vh' }}>
      <Button type="primary" size="large" onClick={() => instance.loginRedirect(loginRequest)}>
        Sign in with Microsoft
      </Button>
    </Flex>
  )
}

export function DevUserPicker() {
  const { devUser, setDevUser } = useSessionStore()
  return (
    <Card title="Choose a development persona" style={{ maxWidth: 560 }}>
      <Typography.Paragraph type="secondary">
        Local development only. Each persona has different application, row, column and measure access, so you can see the
        same report and Jennifer answer differently.
      </Typography.Paragraph>
      <Radio.Group value={devUser} onChange={(e) => setDevUser(e.target.value)}>
        <Space orientation="vertical">
          {devPersonas.map((p) => (
            <Radio key={p.upn} value={p.upn}>
              {p.label}
            </Radio>
          ))}
        </Space>
      </Radio.Group>
    </Card>
  )
}

export function AuthGate({ children }: { children: ReactNode }) {
  const devUser = useSessionStore((s) => s.devUser)
  if (authMode === 'entra' && msalInstance) {
    return (
      <MsalProvider instance={msalInstance}>
        <EntraGate>{children}</EntraGate>
      </MsalProvider>
    )
  }
  if (!devUser) {
    return (
      <Flex justify="center" align="center" style={{ minHeight: '100vh', background: '#f5f7fb' }}>
        <DevUserPicker />
      </Flex>
    )
  }
  return <>{children}</>
}
