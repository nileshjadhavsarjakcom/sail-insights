import { PublicClientApplication, type AccountInfo } from '@azure/msal-browser'
import { useSessionStore } from '../stores/sessionStore'

/**
 * Authentication modes:
 *  - entra: Microsoft Entra ID via MSAL; the API validates the bearer token.
 *  - dev:   choose a seeded persona; sent as X-Dev-User. The API only accepts this in Development.
 *
 * The browser never decides what a user may see. It only proves who the user is;
 * all application, dataset, row, column and measure security is enforced by the API.
 */
export const authMode: 'dev' | 'entra' = import.meta.env.VITE_AUTH_MODE === 'entra' ? 'entra' : 'dev'

const apiScope = import.meta.env.VITE_ENTRA_API_SCOPE as string | undefined

export const msalInstance =
  authMode === 'entra'
    ? new PublicClientApplication({
        auth: {
          clientId: import.meta.env.VITE_ENTRA_CLIENT_ID as string,
          authority: `https://login.microsoftonline.com/${import.meta.env.VITE_ENTRA_TENANT_ID as string}`,
          redirectUri: window.location.origin,
        },
        cache: { cacheLocation: 'sessionStorage' },
      })
    : null

export const loginRequest = { scopes: apiScope ? [apiScope] : [] }

function activeAccount(): AccountInfo | null {
  if (!msalInstance) return null
  return msalInstance.getActiveAccount() ?? msalInstance.getAllAccounts()[0] ?? null
}

export async function getAuthHeaders(): Promise<Record<string, string>> {
  if (authMode === 'dev') {
    const devUser = useSessionStore.getState().devUser
    return devUser ? { 'X-Dev-User': devUser } : {}
  }
  const account = activeAccount()
  if (!msalInstance || !account) return {}
  const token = await msalInstance.acquireTokenSilent({ ...loginRequest, account })
  return { Authorization: `Bearer ${token.accessToken}` }
}

export const devPersonas = [
  { upn: 'sales.exec@sail.local', label: 'Sales Executive (Mumbai, assigned customers, no cost/profit)' },
  { upn: 'sales.manager@sail.local', label: 'Sales Manager (Mumbai branch)' },
  { upn: 'country.head@sail.local', label: 'Country Head (India)' },
  { upn: 'agent.dubai@sail.local', label: 'Overseas Agent (Dubai, restricted cost/profit)' },
  { upn: 'management@sail.local', label: 'Management (global)' },
]
