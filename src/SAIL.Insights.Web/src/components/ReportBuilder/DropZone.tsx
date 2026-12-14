import { useDroppable } from '@dnd-kit/core'
import { Card, Tag, Typography } from 'antd'
import type { ReactNode } from 'react'
import type { Zone } from '../../stores/reportBuilderStore'

interface Props {
  zone: Zone
  title: string
  hint: string
  items: Array<{ key: string; label: string }>
  onRemove: (key: string) => void
  children?: ReactNode
}

export function DropZone({ zone, title, hint, items, onRemove, children }: Props) {
  const { setNodeRef, isOver } = useDroppable({ id: zone })
  return (
    <Card
      ref={setNodeRef}
      size="small"
      title={title}
      style={{ borderStyle: 'dashed', borderColor: isOver ? '#1677ff' : undefined, background: isOver ? '#f0f7ff' : undefined }}
    >
      {items.length === 0 && <Typography.Text type="secondary">{hint}</Typography.Text>}
      {items.map((i) => (
        <Tag key={i.key} closable onClose={() => onRemove(i.key)} style={{ margin: 3 }}>
          {i.label}
        </Tag>
      ))}
      {children}
    </Card>
  )
}
