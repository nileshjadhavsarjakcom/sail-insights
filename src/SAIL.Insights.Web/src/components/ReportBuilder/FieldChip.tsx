import { useDraggable } from '@dnd-kit/core'
import { Tag, Tooltip } from 'antd'

export interface DragItem {
  key: string
  label: string
  kind: 'field' | 'measure'
}

export function FieldChip({ item, description }: { item: DragItem; description?: string }) {
  const { attributes, listeners, setNodeRef, isDragging } = useDraggable({ id: `${item.kind}:${item.key}`, data: item })
  return (
    <Tooltip title={description} placement="right">
      <Tag
        ref={setNodeRef}
        {...listeners}
        {...attributes}
        color={item.kind === 'measure' ? 'green' : 'blue'}
        style={{ cursor: 'grab', opacity: isDragging ? 0.4 : 1, margin: 3, padding: '2px 8px' }}
      >
        {item.label}
      </Tag>
    </Tooltip>
  )
}
