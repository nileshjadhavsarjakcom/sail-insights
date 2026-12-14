import { Result } from 'antd'

export function PlaceholderPage({ title, phase }: { title: string; phase: string }) {
  return <Result status="info" title={title} subTitle={`Planned for ${phase}. The BI_* tables and Quartz.NET job host are already in place.`} />
}
