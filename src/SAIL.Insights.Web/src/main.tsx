import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { App as AntApp, ConfigProvider } from 'antd'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import App from './App'
import { AuthGate } from './security/AuthGate'
import { msalInstance } from './security/auth'

const queryClient = new QueryClient({
  defaultOptions: { queries: { staleTime: 60_000, refetchOnWindowFocus: false } },
})

async function start() {
  if (msalInstance) {
    await msalInstance.initialize()
    const result = await msalInstance.handleRedirectPromise()
    if (result?.account) msalInstance.setActiveAccount(result.account)
  }

  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <ConfigProvider theme={{ token: { colorPrimary: '#1d4ed8', borderRadius: 8 } }}>
        <AntApp>
          <QueryClientProvider client={queryClient}>
            <BrowserRouter>
              <AuthGate>
                <App />
              </AuthGate>
            </BrowserRouter>
          </QueryClientProvider>
        </AntApp>
      </ConfigProvider>
    </StrictMode>,
  )
}

void start()
