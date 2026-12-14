import { Card, Col, Descriptions, Empty, Row, Table, Tag, Typography } from 'antd'
import { useCatalogue, useDatasets } from '../../hooks/useInsights'
import { useApp } from './context'

function DatasetCard({ datasetKey }: { datasetKey: string }) {
  const { data } = useCatalogue(datasetKey)
  if (!data) return null
  return (
    <Card title={data.name} style={{ marginBottom: 16 }}>
      <Typography.Paragraph type="secondary">{data.description}</Typography.Paragraph>
      <Descriptions size="small" column={3} style={{ marginBottom: 12 }}>
        <Descriptions.Item label="Export">{data.permissions.canExport ? 'Allowed' : 'View only'}</Descriptions.Item>
        <Descriptions.Item label="Data scope">{data.permissions.rowFilters.length ? data.permissions.rowFilters.join('; ') : 'All data'}</Descriptions.Item>
        <Descriptions.Item label="Restricted">{data.restricted.length ? data.restricted.join(', ') : 'None'}</Descriptions.Item>
      </Descriptions>
      <Row gutter={16}>
        <Col xs={24} lg={10}>
          <Table size="small" pagination={false} rowKey="key" dataSource={data.fields} columns={[{ title: 'Dimension', dataIndex: 'label' }, { title: 'Type', dataIndex: 'dataType' }]} />
        </Col>
        <Col xs={24} lg={14}>
          <Table
            size="small"
            pagination={false}
            rowKey="key"
            dataSource={data.measures}
            columns={[
              { title: 'Measure', dataIndex: 'label' },
              { title: 'Business definition', dataIndex: 'definition' },
              { title: 'Approved by', dataIndex: 'approvedBy', render: (v: string) => v && <Tag>{v}</Tag> },
            ]}
          />
        </Col>
      </Row>
    </Card>
  )
}

/** The business semantic layer as the user sees it. */
export function DatasetsPage() {
  const { appKey } = useApp()
  const datasets = useDatasets(appKey)
  if (datasets.data?.length === 0) return <Empty description="No datasets available to you in this application." />
  return <>{datasets.data?.map((d) => <DatasetCard key={d.datasetKey} datasetKey={d.datasetKey} />)}</>
}
