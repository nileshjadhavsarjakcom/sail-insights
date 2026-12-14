/*
    SAIL Insights - sample Booking warehouse (dw schema)

    Stands in for data loaded from iCMS / SCL Connect / Arthkosh by the data engineering
    pipelines. The fact table uses a clustered columnstore index for analytical scans.
    The semantic layer (bi.BI_Dataset) points at dw.vw_BookingPerformance, never at the
    operational databases.
*/
SET NOCOUNT ON;
GO

IF SCHEMA_ID('dw') IS NULL EXEC('CREATE SCHEMA dw');
GO

CREATE TABLE dw.DimLocation (
    LocationId      INT          NOT NULL CONSTRAINT PK_DimLocation PRIMARY KEY,
    LocationName    NVARCHAR(50) NOT NULL,
    Country         NVARCHAR(50) NOT NULL,
    Region          NVARCHAR(50) NOT NULL
);

CREATE TABLE dw.DimCustomer (
    CustomerId      INT           NOT NULL CONSTRAINT PK_DimCustomer PRIMARY KEY,
    CustomerCode    NVARCHAR(20)  NOT NULL,
    CustomerName    NVARCHAR(200) NOT NULL,
    LocationId      INT           NOT NULL CONSTRAINT FK_DimCustomer_Location REFERENCES dw.DimLocation(LocationId),
    SalesExecutive  NVARCHAR(100) NOT NULL
);

CREATE TABLE dw.DimCarrier (
    CarrierId       INT           NOT NULL CONSTRAINT PK_DimCarrier PRIMARY KEY,
    CarrierName     NVARCHAR(100) NOT NULL
);

CREATE TABLE dw.DimPort (
    PortId          INT           NOT NULL CONSTRAINT PK_DimPort PRIMARY KEY,
    PortCode        NVARCHAR(10)  NOT NULL,
    PortName        NVARCHAR(100) NOT NULL
);

CREATE TABLE dw.FactBooking (
    BookingId       BIGINT        NOT NULL,
    BookingNo       NVARCHAR(30)  NOT NULL,
    BookingDate     DATE          NOT NULL,
    CustomerId      INT           NOT NULL,
    LocationId      INT           NOT NULL,
    CarrierId       INT           NOT NULL,
    PolPortId       INT           NOT NULL,
    PodPortId       INT           NOT NULL,
    TradeDirection  NVARCHAR(10)  NOT NULL,      -- Export | Import
    ContainerSize   NVARCHAR(5)   NOT NULL,      -- 20 | 40 | 45
    ContainerType   NVARCHAR(10)  NOT NULL,      -- GP | HC | RF
    ContainerQty    INT           NOT NULL,
    TeuFactor       DECIMAL(4,2)  NOT NULL,      -- approved TEU factor per size
    BookingStatus   NVARCHAR(15)  NOT NULL,      -- Confirmed | Completed | Cancelled
    FreightRevenue  DECIMAL(18,2) NOT NULL,      -- INR
    DirectCost      DECIMAL(18,2) NOT NULL,      -- INR
    CarrierBuyRate  DECIMAL(18,2) NOT NULL,      -- INR per container (commercially sensitive)
    TransitDays     INT           NULL
);
CREATE CLUSTERED COLUMNSTORE INDEX CCI_FactBooking ON dw.FactBooking;
GO

/*  Business-friendly view consumed by the semantic layer. */
CREATE VIEW dw.vw_BookingPerformance
AS
SELECT
    f.BookingId,
    f.BookingNo,
    f.BookingDate,
    CONVERT(CHAR(7), f.BookingDate, 126)                                  AS BookingMonth,
    CONCAT('FY', CASE WHEN MONTH(f.BookingDate) >= 4 THEN YEAR(f.BookingDate) ELSE YEAR(f.BookingDate) - 1 END, '-',
           RIGHT(CAST(CASE WHEN MONTH(f.BookingDate) >= 4 THEN YEAR(f.BookingDate) + 1 ELSE YEAR(f.BookingDate) END AS CHAR(4)), 2)) AS FinancialYear,
    c.CustomerCode,
    c.CustomerName,
    c.SalesExecutive,
    l.LocationName                                                        AS BusinessLocation,
    l.Country,
    pol.PortName                                                          AS POL,
    pod.PortName                                                          AS POD,
    f.ContainerSize,
    f.ContainerType,
    cr.CarrierName                                                        AS Carrier,
    f.TradeDirection,
    f.BookingStatus,
    f.ContainerQty,
    CAST(f.ContainerQty * f.TeuFactor AS DECIMAL(18,2))                   AS Teus,
    f.FreightRevenue,
    f.DirectCost,
    f.CarrierBuyRate,
    f.TransitDays
FROM dw.FactBooking f
JOIN dw.DimCustomer c  ON c.CustomerId = f.CustomerId
JOIN dw.DimLocation l  ON l.LocationId = f.LocationId
JOIN dw.DimCarrier  cr ON cr.CarrierId = f.CarrierId
JOIN dw.DimPort     pol ON pol.PortId  = f.PolPortId
JOIN dw.DimPort     pod ON pod.PortId  = f.PodPortId;
GO

/* ---------------------------------------------------------------- Sample data (illustrative) */
INSERT dw.DimLocation VALUES
 (1, N'Mumbai',    N'India',     N'West India'),
 (2, N'Chennai',   N'India',     N'South India'),
 (3, N'Delhi',     N'India',     N'North India'),
 (4, N'Dubai',     N'UAE',       N'Middle East'),
 (5, N'Singapore', N'Singapore', N'South East Asia');

INSERT dw.DimCustomer VALUES
 (1,  N'C001', N'ABC Logistics',       1, N'Rahul Mehta'),
 (2,  N'C002', N'XYZ Shipping',        1, N'Priya Nair'),
 (3,  N'C003', N'Global Freight',      1, N'Rahul Mehta'),
 (4,  N'C004', N'Ocean Transport',     1, N'Priya Nair'),
 (5,  N'C005', N'Coromandel Exports',  2, N'Karthik Iyer'),
 (6,  N'C006', N'Bay Traders',         2, N'Karthik Iyer'),
 (7,  N'C007', N'Capital Imports',     3, N'Anita Sharma'),
 (8,  N'C008', N'Northern Agro',       3, N'Anita Sharma'),
 (9,  N'C009', N'Gulf Star Trading',   4, N'Omar Haddad'),
 (10, N'C010', N'Desert Rose General', 4, N'Omar Haddad'),
 (11, N'C011', N'Lion City Supplies',  5, N'Wei Ling Tan'),
 (12, N'C012', N'Straits Commodities', 5, N'Wei Ling Tan');

INSERT dw.DimCarrier VALUES
 (1, N'Maersk'), (2, N'MSC'), (3, N'CMA CGM'), (4, N'Hapag-Lloyd'), (5, N'ONE'), (6, N'Evergreen');

INSERT dw.DimPort VALUES
 (1, N'INNSA', N'Nhava Sheva'), (2, N'INMAA', N'Chennai'),   (3, N'INMUN', N'Mundra'),
 (4, N'AEJEA', N'Jebel Ali'),   (5, N'SGSIN', N'Singapore'), (6, N'NLRTM', N'Rotterdam'),
 (7, N'USNYC', N'New York'),    (8, N'CNSHA', N'Shanghai'),  (9, N'DEHAM', N'Hamburg');

/*  Deterministic generator: ~4,000 bookings from 1 April 2025 to 13 December 2026. */
;WITH n AS (
    SELECT TOP (4000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
),
g AS (
    SELECT
        i,
        DATEADD(DAY, ABS(CHECKSUM(i * 7919)) % 622, CAST('2025-04-01' AS DATE))       AS BookingDate,
        1 + ABS(CHECKSUM(i * 104729)) % 12                                            AS CustomerId,
        1 + ABS(CHECKSUM(i * 1299709)) % 6                                            AS CarrierId,
        ABS(CHECKSUM(i * 15485863)) % 100                                             AS r1,
        ABS(CHECKSUM(i * 32452843)) % 100                                             AS r2,
        ABS(CHECKSUM(i * 49979687)) % 100                                             AS r3,
        1 + ABS(CHECKSUM(i * 67867967)) % 6                                           AS PodSeed
    FROM n
),
s AS (
    SELECT g.*, c.LocationId,
        CASE WHEN g.r1 < 45 THEN N'20' WHEN g.r1 < 92 THEN N'40' ELSE N'45' END       AS ContainerSize,
        CASE WHEN g.r2 < 60 THEN N'GP' WHEN g.r2 < 90 THEN N'HC' ELSE N'RF' END       AS ContainerType,
        1 + g.r3 % 6                                                                  AS ContainerQty,
        CASE WHEN g.r2 % 10 < 7 THEN N'Export' ELSE N'Import' END                     AS TradeDirection,
        CASE WHEN g.r3 < 8 THEN N'Cancelled'
             WHEN g.BookingDate < DATEADD(DAY, -30, CAST('2026-12-13' AS DATE)) THEN N'Completed'
             ELSE N'Confirmed' END                                                    AS BookingStatus
    FROM g JOIN dw.DimCustomer c ON c.CustomerId = g.CustomerId
)
INSERT dw.FactBooking (BookingId, BookingNo, BookingDate, CustomerId, LocationId, CarrierId, PolPortId, PodPortId,
                       TradeDirection, ContainerSize, ContainerType, ContainerQty, TeuFactor, BookingStatus,
                       FreightRevenue, DirectCost, CarrierBuyRate, TransitDays)
SELECT
    s.i,
    CONCAT('BKG', FORMAT(s.BookingDate, 'yyMM'), RIGHT(CONCAT('00000', s.i), 5)),
    s.BookingDate,
    s.CustomerId,
    s.LocationId,
    s.CarrierId,
    CASE s.LocationId WHEN 1 THEN 1 WHEN 2 THEN 2 WHEN 3 THEN 3 WHEN 4 THEN 4 ELSE 5 END,
    CASE WHEN s.PodSeed + 3 = CASE s.LocationId WHEN 4 THEN 4 WHEN 5 THEN 5 ELSE 0 END THEN 9 ELSE s.PodSeed + 3 END,
    s.TradeDirection,
    s.ContainerSize,
    s.ContainerType,
    s.ContainerQty,
    CASE s.ContainerSize WHEN N'20' THEN 1.00 WHEN N'40' THEN 2.00 ELSE 2.25 END,
    s.BookingStatus,
    rev.Revenue,
    CAST(rev.Revenue * (0.78 + (s.r1 % 30) / 100.0) AS DECIMAL(18,2)),       -- cost between 78% and 107% of revenue
    CAST(rev.Revenue * 0.70 / s.ContainerQty AS DECIMAL(18,2)),
    12 + (s.r2 % 25)
FROM s
CROSS APPLY (SELECT CAST(s.ContainerQty
                     * CASE s.ContainerSize WHEN N'20' THEN 85000 WHEN N'40' THEN 140000 ELSE 155000 END
                     * (0.85 + (s.r2 % 40) / 100.0)
                     * CASE s.ContainerType WHEN N'RF' THEN 1.6 ELSE 1.0 END
                 AS DECIMAL(18,2)) AS Revenue) rev;
GO
