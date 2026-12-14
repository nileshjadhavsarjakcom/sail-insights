import { DndContext, PointerSensor, useSensor, useSensors, type DragEndEvent } from '@dnd-kit/core'
import { DownloadOutlined, SaveOutlined } from '@ant-design/icons'
import { Alert, App, Button, Card, Col, Divider, Empty, Flex, Input, InputNumber, Modal, Row, Select, Space, Spin, Tag, Typography } from 'antd'
import { useEffect, useMemo, useState } from 'react'
import { useCatalogue, useDatasets, useQueryResult } from '../../hooks/useInsights'
import { insightsApi } from '../../services/insightsApi'
import { useReportBuilderStore, type Zone } from '../../stores/reportBuilderStore'
import { DataGrid } from '../DataGrid/DataGrid'
import { FilterBuilder } from '../FilterBuilder/FilterBuilder'
import { DropZone } from './DropZone'
import { FieldChip, type DragItem } from './FieldChip'

/**
 * Self-service report builder: select a dataset, drag fields into Rows / Values / Filters,
 * preview, save as a JSON report definition and export. Only fields the user is permitted to
 * use are offered; the API enforces this again on every query.
 */
export function ReportBuilder({ applicationKey }: { applicationKey: string }) {
  const datasets = useDatasets(applicationKey)
  const { message } = App.useApp()
  const store = useReportBuilderStore()
  const catalogue = useCatalogue(store.datasetKey)
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 4 } }))
  const [saveOpen, setSaveOpen] = useState(false)
  const [name, setName] = useState('')

  useEffect(() => {
    if (!store.datasetKey && datasets.data?.length) store.setDataset(datasets.data[0].datasetKey)
  }, [datasets.data, store])

  const query = store.toQuery()
  const preview = useQueryResult(query)
  const cat = catalogue.data

  const labels = useMemo(() => {
    const map = new Map<string, string>()
    cat?.fields.forEach((f) => map.set(f.key, f.label))
    cat?.measures.forEach((m) => map.set(m.key, m.label))
    return map
  }, [cat])

  const onDragEnd = (e: DragEndEvent) => {
    const item = e.active.data.current as DragItem | undefined
    const zone = e.over?.id as Zone | undefined
    if (!item || !zone) return
    if (zone === 'values' && item.kind !== 'measure') return void message.info('Only measures can be placed in Values.')
    if (zone !== 'values' && item.kind === 'measure') return void message.info('Measures go into Values.')
    store.addToZone(zone, item.key)
  }

  const save = async () => {
    if (!query || !name.trim()) return
    try {
      await insightsApi.saveReport(name.trim(), undefined, {
        query,
        display: { type: 'grid', conditionalFormats: query.measures.map((key) => ({ key, rule: 'negative', style: 'danger' })) },
      })
      message.success('Report saved to My Reports')
      setSaveOpen(false)
    } catch (e) {
      message.error((e as Error).message)
    }
  }

  return (
    <DndContext sensors={sensors} onDragEnd={onDragEnd}>
      <Row gutter={16}>
        <Col xs={24} md={7} lg={6}>
          <Card size="small" title="1. Dataset">
            <Select
              style={{ width: '100%' }}
              loading={datasets.isLoading}
              value={store.datasetKey ?? undefined}
              options={datasets.data?.map((d) => ({ label: d.name, value: d.datasetKey }))}
              onChange={(v) => store.setDataset(v)}
            />
            {cat && (
              <>
                <Divider titlePlacement="start" plain>
                  Dimensions
                </Divider>
                {cat.fields.map((f) => (
                  <FieldChip key={f.key} item={{ key: f.key, label: f.label, kind: 'field' }} description={f.description ?? undefined} />
                ))}
                <Divider titlePlacement="start" plain>
                  Measures
                </Divider>
                {cat.measures.map((m) => (
                  <FieldChip key={m.key} item={{ key: m.key, label: m.label, kind: 'measure' }} description={m.definition} />
                ))}
                {cat.restricted.length > 0 && (
                  <Alert
                    style={{ marginTop: 12 }}
                    type="info"
                    showIcon
                    title="Not available with your access"
                    description={cat.restricted.join(', ')}
                  />
                )}
                {cat.permissions.rowFilters.length > 0 && (
                  <Typography.Paragraph type="secondary" style={{ marginTop: 12, fontSize: 12 }}>
                    Data scope: {cat.permissions.rowFilters.join('; ')}
                  </Typography.Paragraph>
                )}
              </>
            )}
          </Card>
        </Col>

        <Col xs={24} md={17} lg={18}>
          <Space orientation="vertical" style={{ width: '100%' }} size={12}>
            <Row gutter={12}>
              <Col span={8}>
                <DropZone zone="rows" title="Rows" hint="Drag dimensions here" items={store.rows.map((k) => ({ key: k, label: labels.get(k) ?? k }))} onRemove={(k) => store.removeFromZone('rows', k)} />
              </Col>
              <Col span={8}>
                <DropZone zone="values" title="Values" hint="Drag measures here" items={store.values.map((k) => ({ key: k, label: labels.get(k) ?? k }))} onRemove={(k) => store.removeFromZone('values', k)} />
              </Col>
              <Col span={8}>
                <DropZone zone="filters" title="Filters" hint="Drag dimensions here" items={[]} onRemove={() => {}}>
                  <Flex vertical gap={8}>
                    {store.datasetKey &&
                      store.filters.map((f) => (
                        <Flex key={f.field} gap={4} align="end">
                          <FilterBuilder datasetKey={store.datasetKey!} filter={f} label={labels.get(f.field) ?? f.field} onChange={store.setFilter} />
                          <Button size="small" type="text" onClick={() => store.removeFromZone('filters', f.field)}>
                            ✕
                          </Button>
                        </Flex>
                      ))}
                  </Flex>
                </DropZone>
              </Col>
            </Row>

            <Flex gap={12} wrap align="center">
              <span>Sort</span>
              <Select
                allowClear
                style={{ minWidth: 220 }}
                placeholder="None"
                value={store.sort[0] ? `${store.sort[0].key}:${store.sort[0].direction}` : undefined}
                options={[...store.rows, ...store.values].flatMap((k) => [
                  { label: `${labels.get(k)} (descending)`, value: `${k}:desc` },
                  { label: `${labels.get(k)} (ascending)`, value: `${k}:asc` },
                ])}
                onChange={(v?: string) => {
                  if (!v) return store.setSort([])
                  const [key, direction] = v.split(':')
                  store.setSort([{ key, direction: direction as 'asc' | 'desc' }])
                }}
              />
              <span>Rows</span>
              <InputNumber min={1} max={10000} value={store.limit} onChange={(v) => store.setLimit(v ?? 500)} />
              <div style={{ flex: 1 }} />
              <Button icon={<SaveOutlined />} disabled={!query} onClick={() => setSaveOpen(true)}>
                Save report
              </Button>
              <Button
                icon={<DownloadOutlined />}
                disabled={!query || !cat?.permissions.canExport}
                title={cat?.permissions.canExport ? undefined : 'Your access does not include downloads'}
                onClick={() => query && insightsApi.exportExcel('Report', query).catch((e: Error) => message.error(e.message))}
              >
                Excel
              </Button>
            </Flex>

            <Card size="small" title="Preview" extra={preview.data && <Tag>{preview.data.rowCount} rows{preview.data.truncated ? ' (limited)' : ''}</Tag>}>
              {!query && <Empty description="Drag fields into Rows and Values to build your report" />}
              {query && preview.isFetching && !preview.data && <Spin />}
              {query && preview.error && <Alert type="error" title={(preview.error as Error).message} />}
              {query && preview.data && (
                <DataGrid
                  result={preview.data}
                  height={420}
                  conditionalFormats={store.values.map((key) => ({ key, rule: 'negative', style: 'danger' }))}
                />
              )}
            </Card>
          </Space>
        </Col>
      </Row>

      <Modal title="Save report" open={saveOpen} onOk={save} onCancel={() => setSaveOpen(false)} okButtonProps={{ disabled: !name.trim() }}>
        <Input placeholder="Report name" value={name} onChange={(e) => setName(e.target.value)} maxLength={200} />
      </Modal>
    </DndContext>
  )
}
