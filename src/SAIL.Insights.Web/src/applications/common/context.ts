import { useOutletContext, useParams } from 'react-router-dom'
import type { AssignedApplication } from '../../types'

export function useApp() {
  const { appKey = '' } = useParams()
  const { app } = useOutletContext<{ app: AssignedApplication }>()
  return { appKey, app }
}
