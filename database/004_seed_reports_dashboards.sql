/*
    SAIL Insights - standard report and dashboard for Booking Intelligence.
    These are pure JSON configurations; React renders them without code changes.
*/
SET NOCOUNT ON;
GO

DECLARE @app INT = (SELECT ApplicationId FROM bi.BI_Application WHERE ApplicationKey = N'booking');
DECLARE @ds  INT = (SELECT DatasetId FROM bi.BI_Dataset WHERE DatasetKey = N'booking-performance');

/* ---------------------------------------------------------------- Standard report */
INSERT bi.BI_Report (ApplicationId, DatasetId, Name, Description, OwnerUpn, IsStandard, Definition)
VALUES (@app, @ds, N'Customer Profitability', N'TEUs, revenue and gross profit by customer for the current financial year.',
        N'management@sail.local', 1,
N'{
  "query": {
    "datasetKey": "booking-performance",
    "dimensions": ["customerName", "salesExecutive"],
    "measures": ["totalTeus", "freightRevenue", "grossProfit", "profitMargin"],
    "filters": [
      { "field": "tradeDirection", "operator": "in", "values": ["Export"] },
      { "field": "financialYear",  "operator": "in", "values": ["FY2026-27"] }
    ],
    "sort": [{ "key": "grossProfit", "direction": "desc" }],
    "limit": 500
  },
  "display": {
    "type": "grid",
    "conditionalFormats": [{ "key": "grossProfit", "rule": "negative", "style": "danger" }]
  }
}');

DECLARE @report INT = SCOPE_IDENTITY();
INSERT bi.BI_ReportColumn (ReportId, TargetKey, Role, SortOrder) VALUES
 (@report, N'customerName', N'Row', 1), (@report, N'salesExecutive', N'Row', 2),
 (@report, N'totalTeus', N'Value', 3), (@report, N'freightRevenue', N'Value', 4),
 (@report, N'grossProfit', N'Value', 5), (@report, N'profitMargin', N'Value', 6);
INSERT bi.BI_ReportFilter (ReportId, FieldKey, Operator, ValuesJson) VALUES
 (@report, N'tradeDirection', N'in', N'["Export"]'),
 (@report, N'financialYear',  N'in', N'["FY2026-27"]');

INSERT bi.BI_Report (ApplicationId, DatasetId, Name, Description, OwnerUpn, IsStandard, Definition)
VALUES (@app, @ds, N'Carrier Performance', N'Bookings, cancellations and transit time by carrier.',
        N'management@sail.local', 1,
N'{
  "query": {
    "datasetKey": "booking-performance",
    "dimensions": ["carrier"],
    "measures": ["bookingCount", "totalTeus", "cancellationPct", "avgTransitDays"],
    "filters": [],
    "sort": [{ "key": "totalTeus", "direction": "desc" }],
    "limit": 100
  },
  "display": { "type": "grid", "conditionalFormats": [] }
}');

/* ---------------------------------------------------------------- Standard dashboard */
INSERT bi.BI_Dashboard (ApplicationId, Name, Description, OwnerUpn, IsStandard, FiltersJson)
VALUES (@app, N'Booking Overview', N'Standard management dashboard for booking performance.', N'management@sail.local', 1,
N'[
  { "field": "financialYear", "label": "Financial Year", "operator": "in", "values": ["FY2026-27"] }
]');

DECLARE @dash INT = SCOPE_IDENTITY();
DECLARE @w TABLE (Seq INT, WidgetType NVARCHAR(30), Title NVARCHAR(200), Config NVARCHAR(MAX), X INT, Y INT, W INT, H INT);

INSERT @w VALUES
 (1, N'kpi', N'Bookings',
  N'{"query":{"datasetKey":"booking-performance","dimensions":[],"measures":["bookingCount"],"filters":[]},"visual":{"measure":"bookingCount"}}', 0, 0, 3, 2),
 (2, N'kpi', N'Total TEUs',
  N'{"query":{"datasetKey":"booking-performance","dimensions":[],"measures":["totalTeus"],"filters":[]},"visual":{"measure":"totalTeus"}}', 3, 0, 3, 2),
 (3, N'kpi', N'Freight Revenue',
  N'{"query":{"datasetKey":"booking-performance","dimensions":[],"measures":["freightRevenue"],"filters":[]},"visual":{"measure":"freightRevenue"}}', 6, 0, 3, 2),
 (4, N'kpi', N'Gross Profit',
  N'{"query":{"datasetKey":"booking-performance","dimensions":[],"measures":["grossProfit"],"filters":[]},"visual":{"measure":"grossProfit"}}', 9, 0, 3, 2),
 (5, N'line', N'Monthly Freight Revenue',
  N'{"query":{"datasetKey":"booking-performance","dimensions":["bookingMonth"],"measures":["freightRevenue","totalTeus"],"filters":[],"sort":[{"key":"bookingMonth","direction":"asc"}]},"visual":{"xField":"bookingMonth","series":["freightRevenue"]},"refreshSeconds":900}', 0, 2, 8, 4),
 (6, N'pie', N'TEUs by Container Size',
  N'{"query":{"datasetKey":"booking-performance","dimensions":["containerSize"],"measures":["totalTeus"],"filters":[]},"visual":{"categoryField":"containerSize","valueField":"totalTeus"}}', 8, 2, 4, 4),
 (7, N'bar', N'Top 10 Customers by TEUs',
  N'{"query":{"datasetKey":"booking-performance","dimensions":["customerName"],"measures":["totalTeus"],"filters":[],"sort":[{"key":"totalTeus","direction":"desc"}],"limit":10},"visual":{"xField":"customerName","series":["totalTeus"],"horizontal":true}}', 0, 6, 6, 5),
 (8, N'heatmap', N'Port Pair TEUs',
  N'{"query":{"datasetKey":"booking-performance","dimensions":["pol","pod"],"measures":["totalTeus"],"filters":[]},"visual":{"xField":"pod","yField":"pol","valueField":"totalTeus"}}', 6, 6, 6, 5),
 (9, N'grid', N'Carrier Performance',
  N'{"query":{"datasetKey":"booking-performance","dimensions":["carrier"],"measures":["bookingCount","totalTeus","cancellationPct","avgTransitDays"],"filters":[],"sort":[{"key":"totalTeus","direction":"desc"}]},"visual":{}}', 0, 11, 12, 5);

DECLARE @seq INT = 1, @wid INT;
WHILE @seq <= (SELECT MAX(Seq) FROM @w)
BEGIN
    INSERT bi.BI_Widget (DashboardId, WidgetType, Title, Config)
    SELECT @dash, WidgetType, Title, Config FROM @w WHERE Seq = @seq;
    SET @wid = SCOPE_IDENTITY();
    INSERT bi.BI_WidgetLayout (WidgetId, Breakpoint, X, Y, W, H)
    SELECT @wid, N'lg', X, Y, W, H FROM @w WHERE Seq = @seq;
    SET @seq += 1;
END
GO
