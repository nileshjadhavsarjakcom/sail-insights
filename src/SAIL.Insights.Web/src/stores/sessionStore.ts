import { create } from 'zustand'
import { persist } from 'zustand/middleware'

interface SessionState {
  /** Development persona (X-Dev-User). Unused with Entra ID. */
  devUser: string | null
  setDevUser: (upn: string | null) => void
}

export const useSessionStore = create<SessionState>()(
  persist(
    (set) => ({
      devUser: null,
      setDevUser: (devUser) => set({ devUser }),
    }),
    { name: 'sail-insights-session' },
  ),
)
