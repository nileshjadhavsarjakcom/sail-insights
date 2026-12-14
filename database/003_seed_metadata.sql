/*
    SAIL Insights - seed metadata for the Booking Intelligence pilot.
    Users here are development personas matching the security matrix in the concept note.
    In production BI_User is synchronised from Microsoft Entra ID.
*/
SET NOCOUNT ON;
GO

/* ---------------------------------------------------------------- Applications */
INSERT bi.BI_Application (ApplicationKey, Name, Description, Icon, SortOrder) VALUES
 (N'sales',      N'Sales Intelligence',      N'Enquiries, conversions, customers, sales performance', N'rise',        1),
 (N'pricing',    N'Pricing Intelligence',    N'Freight trends, quotations, win/loss analysis',        N'dollar',      2),
 (N'booking',    N'Booking Intelligence',    N'Bookings, cancellations, carrier performance',         N'container',   3),
 (N'operations', N'Operations Intelligence', N'Container movements, inventory, turnaround time',      N'deployment',  4),
 (N'finance',    N'Finance Intelligence',    N'Revenue, profitability, receivables, payables',        N'bank',        5),
 (N'arthkosh',   N'Arthkosh Intelligence',   N'Expenses, provisions, vendor analysis, cost control',  N'audit',       6),
 (N'equipment',  N'Equipment Intelligence',  N'Utilisation, idle inventory, repositioning',           N'inbox',       7),
 (N'customer',   N'Customer Intelligence',   N'Customer journey, retention, behaviour',               N'team',        8),
 (N'management', N'Management Intelligence', N'Consolidated organisational KPIs',                     N'fund',        9);

/* ---------------------------------------------------------------- Users (development personas) */
INSERT bi.BI_User (UserPrincipalName, DisplayName, RoleCode, Department) VALUES
 (N'sales.exec@sail.local',    N'Rahul Mehta (Sales Executive, Mumbai)', N'SalesExecutive', N'Sales'),
 (N'sales.manager@sail.local', N'Meera Joshi (Sales Manager, Mumbai)',   N'SalesManager',   N'Sales'),
 (N'country.head@sail.local',  N'Vikram Rao (Country Head, India)',      N'CountryHead',    N'Management'),
 (N'agent.dubai@sail.local',   N'Omar Haddad (Overseas Agent, Dubai)',   N'OverseasAgent',  N'Agency'),
 (N'management@sail.local',    N'Leadership Team (Global)',              N'Management',     N'Management');

/* ---------------------------------------------------------------- Dataset: Booking Performance */
DECLARE @booking INT = (SELECT ApplicationId FROM bi.BI_Application WHERE ApplicationKey = N'booking');

INSERT bi.BI_Dataset (ApplicationId, DatasetKey, Name, Description, SourceSchema, SourceObject, DefaultDateFieldKey, MaxRows)
VALUES (@booking, N'booking-performance', N'Booking Performance',
        N'Bookings with customer, route, carrier, container and commercial measures.',
        N'dw', N'vw_BookingPerformance', N'bookingDate', 10000);

DECLARE @ds INT = SCOPE_IDENTITY();

INSERT bi.BI_DatasetField (DatasetId, FieldKey, DisplayName, SourceColumn, DataType, FieldKind, Synonyms, SortOrder) VALUES
 (@ds, N'bookingDate',      N'Booking Date',      N'BookingDate',      N'date',   N'Dimension', N'date,booked on',                       1),
 (@ds, N'bookingMonth',     N'Booking Month',     N'BookingMonth',     N'string', N'Dimension', N'month,monthly,trend',                  2),
 (@ds, N'financialYear',    N'Financial Year',    N'FinancialYear',    N'string', N'Dimension', N'fy,year',                              3),
 (@ds, N'customerCode',     N'Customer Code',     N'CustomerCode',     N'string', N'Dimension', NULL,                                    4),
 (@ds, N'customerName',     N'Customer Name',     N'CustomerName',     N'string', N'Dimension', N'customer,customers,client,clients',    5),
 (@ds, N'salesExecutive',   N'Sales Executive',   N'SalesExecutive',   N'string', N'Dimension', N'sales person,salesperson,executive',   6),
 (@ds, N'businessLocation', N'Business Location', N'BusinessLocation', N'string', N'Dimension', N'branch,location,office',               7),
 (@ds, N'country',          N'Country',           N'Country',          N'string', N'Dimension', N'nation',            8),
 (@ds, N'pol',              N'POL',               N'POL',              N'string', N'Dimension', N'port of loading,origin',               9),
 (@ds, N'pod',              N'POD',               N'POD',              N'string', N'Dimension', N'port of discharge,destination',       10),
 (@ds, N'containerSize',    N'Container Size',    N'ContainerSize',    N'string', N'Dimension', N'size,equipment size',                 11),
 (@ds, N'containerType',    N'Container Type',    N'ContainerType',    N'string', N'Dimension', N'type,equipment type',                 12),
 (@ds, N'carrier',          N'Carrier',           N'Carrier',          N'string', N'Dimension', N'carriers,line,shipping line',         13),
 (@ds, N'tradeDirection',   N'Trade Direction',   N'TradeDirection',   N'string', N'Dimension', N'direction,trade',             14),
 (@ds, N'bookingStatus',    N'Booking Status',    N'BookingStatus',    N'string', N'Dimension', N'status',                              15),
 (@ds, N'bookingNo',        N'Booking No',        N'BookingNo',        N'string', N'Dimension', N'booking number,transaction',          16),
 -- Hidden source columns: only reachable through approved measures, securable individually
 (@ds, N'bookingId',        N'Booking Id',        N'BookingId',        N'number', N'Hidden',    NULL, 100),
 (@ds, N'teus',             N'TEUs (raw)',        N'Teus',             N'number', N'Hidden',    NULL, 101),
 (@ds, N'revenueAmount',    N'Revenue (raw)',     N'FreightRevenue',   N'number', N'Hidden',    NULL, 102),
 (@ds, N'directCost',       N'Direct Cost (raw)', N'DirectCost',       N'number', N'Hidden',    NULL, 103),
 (@ds, N'carrierBuyRate',   N'Carrier Buy Rate',  N'CarrierBuyRate',   N'number', N'Hidden',    NULL, 104),
 (@ds, N'transitDays',      N'Transit Days (raw)',N'TransitDays',      N'number', N'Hidden',    NULL, 105);

/*  Approved business calculations (Section 8 of the concept). */
INSERT bi.BI_Measure (DatasetId, MeasureKey, DisplayName, Expression, RequiredFieldKeys, Format, BusinessDefinition, Synonyms, ApprovedBy, ApprovedOn, SortOrder) VALUES
 (@ds, N'bookingCount', N'Booking Count',
  N'COUNT(DISTINCT CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[BookingId] END)',
  N'bookingId', N'number', N'Distinct eligible (non-cancelled) booking count', N'bookings,booking volume,volume,number of bookings', N'Head of Booking', '2026-12-01', 1),
 (@ds, N'totalTeus', N'Total TEUs',
  N'SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[Teus] ELSE 0 END)',
  N'teus', N'number', N'Container quantity x approved TEU factor, excluding cancelled bookings', N'teu,teus,volume in teu', N'Head of Booking', '2026-12-01', 2),
 (@ds, N'freightRevenue', N'Freight Revenue',
  N'SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[FreightRevenue] ELSE 0 END)',
  N'revenueAmount', N'currency', N'Recognised freight revenue, excluding cancelled bookings', N'revenue,sales,turnover,freight', N'Head of Finance', '2026-12-01', 3),
 (@ds, N'totalCost', N'Total Cost',
  N'SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[DirectCost] ELSE 0 END)',
  N'directCost', N'currency', N'Applicable direct cost, excluding cancelled bookings', N'cost,costs,direct cost', N'Head of Finance', '2026-12-01', 4),
 (@ds, N'grossProfit', N'Gross Profit',
  N'SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[FreightRevenue] - [t].[DirectCost] ELSE 0 END)',
  N'revenueAmount,directCost', N'currency', N'Recognised revenue - applicable direct cost', N'profit,gp,gross profit,margin amount,profitability', N'Head of Finance', '2026-12-01', 5),
 (@ds, N'profitMargin', N'Profit Margin %',
  N'CAST(SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[FreightRevenue] - [t].[DirectCost] ELSE 0 END) * 100.0 / NULLIF(SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[FreightRevenue] ELSE 0 END), 0) AS DECIMAL(9,2))',
  N'revenueAmount,directCost', N'percent', N'Gross profit / revenue x 100', N'margin,margin %,profit margin', N'Head of Finance', '2026-12-01', 6),
 (@ds, N'profitPerTeu', N'Profit per TEU',
  N'CAST(SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[FreightRevenue] - [t].[DirectCost] ELSE 0 END) / NULLIF(SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[Teus] ELSE 0 END), 0) AS DECIMAL(18,2))',
  N'revenueAmount,directCost,teus', N'currency', N'Gross profit / total TEUs', N'profit per teu,gp per teu', N'Head of Finance', '2026-12-01', 7),
 (@ds, N'averageFreight', N'Average Freight',
  N'CAST(SUM(CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[FreightRevenue] ELSE 0 END) / NULLIF(COUNT(DISTINCT CASE WHEN [t].[BookingStatus] <> ''Cancelled'' THEN [t].[BookingId] END), 0) AS DECIMAL(18,2))',
  N'revenueAmount,bookingId', N'currency', N'Freight revenue / booking count', N'average freight,avg freight,freight per booking', N'Head of Booking', '2026-12-01', 8),
 (@ds, N'cancellationPct', N'Cancellation %',
  N'CAST(SUM(CASE WHEN [t].[BookingStatus] = ''Cancelled'' THEN 1 ELSE 0 END) * 100.0 / NULLIF(COUNT(*), 0) AS DECIMAL(9,2))',
  NULL, N'percent', N'Cancelled bookings / all bookings x 100', N'cancellation,cancellations,cancel rate', N'Head of Booking', '2026-12-01', 9),
 (@ds, N'avgTransitDays', N'Average Transit Days',
  N'CAST(AVG(CAST([t].[TransitDays] AS DECIMAL(10,2))) AS DECIMAL(9,1))',
  N'transitDays', N'number', N'Average of transit days across bookings', N'transit,transit time,transit days', N'Head of Operations', '2026-12-01', 10),
 (@ds, N'avgCarrierBuyRate', N'Average Carrier Buy Rate',
  N'CAST(AVG([t].[CarrierBuyRate]) AS DECIMAL(18,2))',
  N'carrierBuyRate', N'currency', N'Average carrier buying rate per container', N'buy rate,buying rate,carrier rate', N'Head of Procurement', '2026-12-01', 11);

/* ---------------------------------------------------------------- Access (Section 7 matrix) */
INSERT bi.BI_UserAccess (UserPrincipalName, ApplicationId, DatasetId, UnrestrictedRows, CanExport, CanShare, ShareScope, CanUseAI)
SELECT u.Upn, a.ApplicationId, NULL, u.Unrestricted, u.CanExport, u.CanShare, u.ShareScope, 1
FROM (VALUES
    (N'sales.exec@sail.local',    0, 0, 1, N'Department'),
    (N'sales.manager@sail.local', 0, 1, 1, N'Department'),
    (N'country.head@sail.local',  0, 1, 1, N'Organisation'),
    (N'agent.dubai@sail.local',   0, 0, 0, N'None'),
    (N'management@sail.local',    1, 1, 1, N'Organisation')
) u(Upn, Unrestricted, CanExport, CanShare, ShareScope)
CROSS JOIN bi.BI_Application a
WHERE a.ApplicationKey IN (N'sales', N'booking')
   OR (u.Upn IN (N'country.head@sail.local', N'management@sail.local') AND a.ApplicationKey IN (N'finance', N'management'));

/* Row-level: location, customer */
INSERT bi.BI_RowSecurity (UserPrincipalName, DatasetId, FieldKey, ValuesJson, Description) VALUES
 (N'sales.exec@sail.local',    @ds, N'customerCode',     N'["C001","C003"]', N'Assigned customers'),
 (N'sales.manager@sail.local', @ds, N'businessLocation', N'["Mumbai"]',      N'Branch'),
 (N'country.head@sail.local',  @ds, N'country',          N'["India"]',       N'Country'),
 (N'agent.dubai@sail.local',   @ds, N'businessLocation', N'["Dubai"]',       N'Agency location'),
 (N'agent.dubai@sail.local',   @ds, N'customerCode',     N'["C009"]',        N'Assigned customers');

/* Column / measure-level */
INSERT bi.BI_FieldSecurity (PrincipalType, PrincipalId, DatasetId, TargetKey) VALUES
 (N'Role', N'SalesExecutive', @ds, N'directCost'),        -- removes Total Cost, Gross Profit, Margin, Profit/TEU
 (N'Role', N'SalesExecutive', @ds, N'carrierBuyRate'),
 (N'Role', N'SalesManager',   @ds, N'carrierBuyRate'),
 (N'Role', N'OverseasAgent',  @ds, N'directCost'),
 (N'Role', N'OverseasAgent',  @ds, N'carrierBuyRate');
GO
