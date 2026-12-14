import { CloseCircleOutlined, FullscreenOutlined, HolderOutlined } from '@ant-design/icons'
import { App, Button, Card, Flex, Modal, Space, Tag, Typography } from 'antd'
import { useMemo, useState } from 'react'
import ReactGridLayout, { useContainerWidth, verticalCompactor, type Layout } from 'react-grid-layout'
import 'react-grid-layout/css/styles.css'
import { withDashboardFilters } from '../../hooks/useInsights'
import { insightsApi } from '../../services/insightsApi'
import type { Dashboard, DashboardFilter, Widget } from '../../types'
import { FilterBuilder } from '../FilterBuilder/FilterBuilder'
import { WidgetRenderer } from '../WidgetDesigner/WidgetRenderer'

interface Props {
  dashboard: Dashboard
  editable: boolean
}

/**
 * Renders a dashboard purely from its JSON definition: common filters, widgets and layout.
 * Supports drag/resize (owners), cross-filtering (click a chart to filter the others) and full-screen.
 */
export function DashboardView({ dashboard, editable }: Props) {
  const { width, containerRef, mounted } = useContainerWidth()
  const { message } = App.useApp()
  const [filters, setFilters] = useState<DashboardFilter[]>(dashboard.filters)
  const [crossFilter, setCrossFilter] = useState<{ field: string; value: string; source: number } | null>(null)
  const [fullScreen, setFullScreen] = useState<Widget | null>(null)
  const datasetKey = dashboard.widgets.find((w) => w.config.query)?.config.query?.datasetKey

  const layout = useMemo<Layout>(
    () => dashboard.widgets.map((w) => ({ i: String(w.widgetId), ...w.layout, minW: 2, minH: 2 })),
    [dashboard.widgets],
  )

  const effectiveFilters = (widget: Widget): DashboardFilter[] =>
    crossFilter && crossFilter.source !== widget.widgetId
      ? [...filters, { field: crossFilter.field, label: crossFilter.field, operator: 'in', values: [crossFilter.value] }]
      : filters

  const saveLayout = async (next: Layout) => {
    if (!editable) return
    const changed = next.some((l) => {
      const w = dashboard.widgets.find((x) => String(x.widgetId) === l.i)?.layout
      return !w || w.x !== l.x || w.y !== l.y || w.w !== l.w || w.h !== l.h
    })
    if (!changed) return
    try {
      await insightsApi.saveLayout(dashboard.dashboardId, next.map((l) => ({ widgetId: Number(l.i), x: l.x, y: l.y, w: l.w, h: l.h })))
    } catch (e) {
      message.error((e as Error).message)
    }
  }

  return (
    <div>
      <Flex gap={16} wrap align="end" style={{ marginBottom: 12 }}>
        {datasetKey &&
          filters.map((f) => (
            <FilterBuilder
              key={f.field}
              datasetKey={datasetKey}
              filter={f}
              label={f.label}
              onChange={(next) => setFilters((all) => all.map((x) => (x.field === f.field ? { ...x, ...next } : x)))}
            />
          ))}
        {crossFilter && (
          <Tag closable onClose={() => setCrossFilter(null)} icon={<CloseCircleOutlined />} color="blue">
            {crossFilter.field} = {crossFilter.value}
          </Tag>
        )}
      </Flex>

      <div ref={containerRef}>
        {mounted && (
          <ReactGridLayout
            width={width}
            layout={layout}
            gridConfig={{ cols: 12, rowHeight: 56, margin: [12, 12] }}
            dragConfig={{ enabled: editable, handle: '.widget-drag-handle' }}
            resizeConfig={{ enabled: editable }}
            compactor={verticalCompactor}
            onLayoutChange={(next) => void saveLayout(next)}
          >
            {dashboard.widgets.map((w) => (
              <div key={w.widgetId}>
                <Card
                  size="small"
                  title={
                    <Space>
                      {editable && <HolderOutlined className="widget-drag-handle" style={{ cursor: 'move' }} />}
                      <Typography.Text strong>{w.title}</Typography.Text>
                    </Space>
                  }
                  extra={<Button type="text" size="small" icon={<FullscreenOutlined />} onClick={() => setFullScreen(w)} />}
                  style={{ height: '100%', display: 'flex', flexDirection: 'column' }}
                  styles={{ body: { flex: 1, minHeight: 0, overflow: 'auto' } }}
                >
                  <WidgetRenderer
                    widgetType={w.widgetType}
                    config={w.config}
                    query={withDashboardFilters(w.config.query, effectiveFilters(w))}
                    applicationKey={dashboard.applicationKey}
                    onSelect={(field, value) => setCrossFilter({ field, value, source: w.widgetId })}
                  />
                </Card>
              </div>
            ))}
          </ReactGridLayout>
        )}
      </div>

      <Modal open={!!fullScreen} onCancel={() => setFullScreen(null)} footer={null} width="90vw" title={fullScreen?.title} destroyOnHidden>
        {fullScreen && (
          <div style={{ height: '70vh' }}>
            <WidgetRenderer
              widgetType={fullScreen.widgetType}
              config={fullScreen.config}
              query={withDashboardFilters(fullScreen.config.query, effectiveFilters(fullScreen))}
              applicationKey={dashboard.applicationKey}
            />
          </div>
        )}
      </Modal>
    </div>
  )
}
