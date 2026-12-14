import { Navigate, Route, Routes } from 'react-router-dom'
import { DatasetsPage } from './applications/common/DatasetsPage'
import { OverviewPage } from './applications/common/OverviewPage'
import { PlaceholderPage } from './applications/common/PlaceholderPage'
import { ReportBuilderPage } from './applications/common/ReportBuilderPage'
import { ReportsPage } from './applications/common/ReportsPage'
import { ReportViewPage } from './applications/common/ReportViewPage'
import { AskJenniferPage } from './applications/common/AskJenniferPage'
import { AppShell } from './layouts/AppShell'
import { LandingPage } from './layouts/LandingPage'

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<LandingPage />} />
      <Route path="/app/:appKey" element={<AppShell />}>
        <Route index element={<OverviewPage />} />
        <Route path="dashboards" element={<OverviewPage mine />} />
        <Route path="reports/standard" element={<ReportsPage scope="standard" />} />
        <Route path="reports/mine" element={<ReportsPage scope="mine" />} />
        <Route path="reports/shared" element={<ReportsPage scope="shared" />} />
        <Route path="reports/:reportId" element={<ReportViewPage />} />
        <Route path="builder" element={<ReportBuilderPage />} />
        <Route path="datasets" element={<DatasetsPage />} />
        <Route path="ask" element={<AskJenniferPage />} />
        <Route path="alerts" element={<PlaceholderPage title="Alerts" phase="Phase 5 (alerts and proactive insights)" />} />
        <Route path="subscriptions" element={<PlaceholderPage title="Subscriptions" phase="Phase 5 (scheduled delivery)" />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
