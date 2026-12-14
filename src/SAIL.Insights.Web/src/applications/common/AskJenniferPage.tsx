import { Result } from 'antd'
import { AIChat } from '../../components/AIChat/AIChat'
import { useApp } from './context'

export function AskJenniferPage() {
  const { appKey, app } = useApp()
  if (!app.canUseAI) return <Result status="403" subTitle="Jennifer is not enabled for you in this application." />
  return <AIChat key={appKey} applicationKey={appKey} />
}
