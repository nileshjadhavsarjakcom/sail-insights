/*
    SAIL Insights - metadata schema (BI_*)

    Everything the platform renders (datasets, measures, reports, dashboards, widgets)
    is stored here as metadata. Report and widget definitions are JSON documents that
    the React application renders dynamically, so new reports need no deployment.

    Security tables (BI_UserAccess, BI_RowSecurity, BI_FieldSecurity) are read by the
    .NET query engine on every request. The same rules apply to reports, dashboards,
    exports, subscriptions, shared reports and Jennifer (AI).
*/
SET NOCOUNT ON;
GO

IF SCHEMA_ID('bi') IS NULL EXEC('CREATE SCHEMA bi');
GO

/* ---------------------------------------------------------------- Applications */
CREATE TABLE bi.BI_Application (
    ApplicationId       INT IDENTITY(1,1) CONSTRAINT PK_BI_Application PRIMARY KEY,
    ApplicationKey      NVARCHAR(50)  NOT NULL CONSTRAINT UQ_BI_Application_Key UNIQUE,
    Name                NVARCHAR(100) NOT NULL,
    Description         NVARCHAR(500) NULL,
    Icon                NVARCHAR(50)  NULL,
    SortOrder           INT           NOT NULL CONSTRAINT DF_BI_Application_Sort DEFAULT 0,
    IsActive            BIT           NOT NULL CONSTRAINT DF_BI_Application_Active DEFAULT 1
);

/* ---------------------------------------------------------------- Users (profile mirror of Entra ID) */
CREATE TABLE bi.BI_User (
    UserId              INT IDENTITY(1,1) CONSTRAINT PK_BI_User PRIMARY KEY,
    UserPrincipalName   NVARCHAR(256) NOT NULL CONSTRAINT UQ_BI_User_Upn UNIQUE,
    DisplayName         NVARCHAR(200) NOT NULL,
    RoleCode            NVARCHAR(50)  NOT NULL,          -- SalesExecutive, SalesManager, CountryHead, OverseasAgent, Management
    Department          NVARCHAR(100) NULL,
    IsActive            BIT           NOT NULL CONSTRAINT DF_BI_User_Active DEFAULT 1
);

/* ---------------------------------------------------------------- Semantic layer */
CREATE TABLE bi.BI_Dataset (
    DatasetId           INT IDENTITY(1,1) CONSTRAINT PK_BI_Dataset PRIMARY KEY,
    ApplicationId       INT           NOT NULL CONSTRAINT FK_BI_Dataset_App REFERENCES bi.BI_Application(ApplicationId),
    DatasetKey          NVARCHAR(100) NOT NULL CONSTRAINT UQ_BI_Dataset_Key UNIQUE,
    Name                NVARCHAR(200) NOT NULL,
    Description         NVARCHAR(1000) NULL,
    SourceSchema        SYSNAME       NOT NULL,          -- e.g. dw
    SourceObject        SYSNAME       NOT NULL,          -- e.g. vw_BookingPerformance
    DefaultDateFieldKey NVARCHAR(100) NULL,
    MaxRows             INT           NOT NULL CONSTRAINT DF_BI_Dataset_MaxRows DEFAULT 10000,
    IsActive            BIT           NOT NULL CONSTRAINT DF_BI_Dataset_Active DEFAULT 1
);

/*  FieldKind:
      Dimension - groupable / filterable business attribute
      Hidden    - source column used only by measures; never selectable, but can be secured  */
CREATE TABLE bi.BI_DatasetField (
    FieldId             INT IDENTITY(1,1) CONSTRAINT PK_BI_DatasetField PRIMARY KEY,
    DatasetId           INT           NOT NULL CONSTRAINT FK_BI_DatasetField_Dataset REFERENCES bi.BI_Dataset(DatasetId),
    FieldKey            NVARCHAR(100) NOT NULL,
    DisplayName         NVARCHAR(200) NOT NULL,
    SourceColumn        SYSNAME       NOT NULL,          -- physical column in SourceObject (identifier only, never an expression)
    DataType            NVARCHAR(20)  NOT NULL,          -- string | number | date
    FieldKind           NVARCHAR(20)  NOT NULL CONSTRAINT DF_BI_DatasetField_Kind DEFAULT 'Dimension',
    Synonyms            NVARCHAR(500) NULL,              -- comma separated, used by Jennifer
    Description         NVARCHAR(500) NULL,
    SortOrder           INT           NOT NULL CONSTRAINT DF_BI_DatasetField_Sort DEFAULT 0,
    CONSTRAINT UQ_BI_DatasetField UNIQUE (DatasetId, FieldKey),
    CONSTRAINT CK_BI_DatasetField_Kind CHECK (FieldKind IN ('Dimension','Hidden')),
    CONSTRAINT CK_BI_DatasetField_Type CHECK (DataType IN ('string','number','date'))
);

CREATE TABLE bi.BI_DatasetRelation (
    RelationId          INT IDENTITY(1,1) CONSTRAINT PK_BI_DatasetRelation PRIMARY KEY,
    FromDatasetId       INT           NOT NULL CONSTRAINT FK_BI_DatasetRelation_From REFERENCES bi.BI_Dataset(DatasetId),
    ToDatasetId         INT           NOT NULL CONSTRAINT FK_BI_DatasetRelation_To   REFERENCES bi.BI_Dataset(DatasetId),
    FromFieldKey        NVARCHAR(100) NOT NULL,
    ToFieldKey          NVARCHAR(100) NOT NULL,
    Cardinality         NVARCHAR(20)  NOT NULL,          -- ManyToOne | OneToMany | OneToOne
    IsApproved          BIT           NOT NULL CONSTRAINT DF_BI_DatasetRelation_Approved DEFAULT 0
);

/*  Measure expressions are authored by data engineers and approved by business HODs.
    They are the ONLY place SQL expressions live; user and AI requests reference measures by key.
    RequiredFieldKeys lists source fields the measure reads, so securing a field also secures
    every measure derived from it (e.g. denying DirectCost denies Gross Profit).            */
CREATE TABLE bi.BI_Measure (
    MeasureId           INT IDENTITY(1,1) CONSTRAINT PK_BI_Measure PRIMARY KEY,
    DatasetId           INT           NOT NULL CONSTRAINT FK_BI_Measure_Dataset REFERENCES bi.BI_Dataset(DatasetId),
    MeasureKey          NVARCHAR(100) NOT NULL,
    DisplayName         NVARCHAR(200) NOT NULL,
    Expression          NVARCHAR(1000) NOT NULL,         -- aggregate SQL over [t].[Column] references
    RequiredFieldKeys   NVARCHAR(500) NULL,              -- comma separated field keys
    Format              NVARCHAR(20)  NOT NULL CONSTRAINT DF_BI_Measure_Format DEFAULT 'number',  -- number | currency | percent
    BusinessDefinition  NVARCHAR(1000) NOT NULL,
    Synonyms            NVARCHAR(500) NULL,
    ApprovedBy          NVARCHAR(200) NULL,
    ApprovedOn          DATE          NULL,
    SortOrder           INT           NOT NULL CONSTRAINT DF_BI_Measure_Sort DEFAULT 0,
    CONSTRAINT UQ_BI_Measure UNIQUE (DatasetId, MeasureKey)
);

/* ---------------------------------------------------------------- Security */
/*  Application and dataset access. DatasetId NULL = every dataset of the application.
    UnrestrictedRows = 1 lets the user see all rows; otherwise BI_RowSecurity must grant rows
    (no row rules and not unrestricted = no rows, i.e. fail closed).                         */
CREATE TABLE bi.BI_UserAccess (
    UserAccessId        INT IDENTITY(1,1) CONSTRAINT PK_BI_UserAccess PRIMARY KEY,
    UserPrincipalName   NVARCHAR(256) NOT NULL,
    ApplicationId       INT           NOT NULL CONSTRAINT FK_BI_UserAccess_App REFERENCES bi.BI_Application(ApplicationId),
    DatasetId           INT           NULL     CONSTRAINT FK_BI_UserAccess_Dataset REFERENCES bi.BI_Dataset(DatasetId),
    UnrestrictedRows    BIT           NOT NULL CONSTRAINT DF_BI_UserAccess_Unrestricted DEFAULT 0,
    CanExport           BIT           NOT NULL CONSTRAINT DF_BI_UserAccess_Export DEFAULT 0,
    CanShare            BIT           NOT NULL CONSTRAINT DF_BI_UserAccess_Share DEFAULT 0,
    ShareScope          NVARCHAR(20)  NOT NULL CONSTRAINT DF_BI_UserAccess_ShareScope DEFAULT 'None', -- None | Department | Organisation
    CanUseAI            BIT           NOT NULL CONSTRAINT DF_BI_UserAccess_AI DEFAULT 1
);
CREATE INDEX IX_BI_UserAccess_Upn ON bi.BI_UserAccess(UserPrincipalName);

/*  Row-level security (location, customer, transaction). Values are OR-ed within a field and
    AND-ed across fields. ValuesJson is a JSON array of allowed values.                       */
CREATE TABLE bi.BI_RowSecurity (
    RowSecurityId       INT IDENTITY(1,1) CONSTRAINT PK_BI_RowSecurity PRIMARY KEY,
    UserPrincipalName   NVARCHAR(256) NOT NULL,
    DatasetId           INT           NOT NULL CONSTRAINT FK_BI_RowSecurity_Dataset REFERENCES bi.BI_Dataset(DatasetId),
    FieldKey            NVARCHAR(100) NOT NULL,
    ValuesJson          NVARCHAR(MAX) NOT NULL CONSTRAINT CK_BI_RowSecurity_Json CHECK (ISJSON(ValuesJson) = 1),
    Description         NVARCHAR(200) NULL
);
CREATE INDEX IX_BI_RowSecurity_Upn ON bi.BI_RowSecurity(UserPrincipalName, DatasetId);

/*  Column / measure-level security. PrincipalType = Role (BI_User.RoleCode) or User (UPN).
    TargetKey is a field key or a measure key.                                                */
CREATE TABLE bi.BI_FieldSecurity (
    FieldSecurityId     INT IDENTITY(1,1) CONSTRAINT PK_BI_FieldSecurity PRIMARY KEY,
    PrincipalType       NVARCHAR(10)  NOT NULL CONSTRAINT CK_BI_FieldSecurity_Type CHECK (PrincipalType IN ('Role','User')),
    PrincipalId         NVARCHAR(256) NOT NULL,
    DatasetId           INT           NOT NULL CONSTRAINT FK_BI_FieldSecurity_Dataset REFERENCES bi.BI_Dataset(DatasetId),
    TargetKey           NVARCHAR(100) NOT NULL,
    Access              NVARCHAR(10)  NOT NULL CONSTRAINT DF_BI_FieldSecurity_Access DEFAULT 'Deny' CONSTRAINT CK_BI_FieldSecurity_Access CHECK (Access IN ('Deny'))
);
CREATE INDEX IX_BI_FieldSecurity_Principal ON bi.BI_FieldSecurity(PrincipalType, PrincipalId, DatasetId);

/* ---------------------------------------------------------------- Reports */
/*  Definition is the JSON document rendered by React (query + layout + formatting).
    BI_ReportColumn / BI_ReportFilter are projections of it for search, lineage and impact
    analysis (e.g. "which reports use Gross Profit?").                                       */
CREATE TABLE bi.BI_Report (
    ReportId            INT IDENTITY(1,1) CONSTRAINT PK_BI_Report PRIMARY KEY,
    ApplicationId       INT           NOT NULL CONSTRAINT FK_BI_Report_App REFERENCES bi.BI_Application(ApplicationId),
    DatasetId           INT           NOT NULL CONSTRAINT FK_BI_Report_Dataset REFERENCES bi.BI_Dataset(DatasetId),
    Name                NVARCHAR(200) NOT NULL,
    Description         NVARCHAR(1000) NULL,
    OwnerUpn            NVARCHAR(256) NOT NULL,
    IsStandard          BIT           NOT NULL CONSTRAINT DF_BI_Report_Standard DEFAULT 0,
    Definition          NVARCHAR(MAX) NOT NULL CONSTRAINT CK_BI_Report_Json CHECK (ISJSON(Definition) = 1),
    CreatedOn           DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_Report_Created DEFAULT SYSUTCDATETIME(),
    ModifiedOn          DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_Report_Modified DEFAULT SYSUTCDATETIME()
);

CREATE TABLE bi.BI_ReportColumn (
    ReportColumnId      INT IDENTITY(1,1) CONSTRAINT PK_BI_ReportColumn PRIMARY KEY,
    ReportId            INT           NOT NULL CONSTRAINT FK_BI_ReportColumn_Report REFERENCES bi.BI_Report(ReportId) ON DELETE CASCADE,
    TargetKey           NVARCHAR(100) NOT NULL,
    Role                NVARCHAR(20)  NOT NULL,          -- Row | Column | Value
    SortOrder           INT           NOT NULL
);

CREATE TABLE bi.BI_ReportFilter (
    ReportFilterId      INT IDENTITY(1,1) CONSTRAINT PK_BI_ReportFilter PRIMARY KEY,
    ReportId            INT           NOT NULL CONSTRAINT FK_BI_ReportFilter_Report REFERENCES bi.BI_Report(ReportId) ON DELETE CASCADE,
    FieldKey            NVARCHAR(100) NOT NULL,
    Operator            NVARCHAR(20)  NOT NULL,
    ValuesJson          NVARCHAR(MAX) NOT NULL
);

CREATE TABLE bi.BI_ReportShare (
    ReportShareId       INT IDENTITY(1,1) CONSTRAINT PK_BI_ReportShare PRIMARY KEY,
    ReportId            INT           NOT NULL CONSTRAINT FK_BI_ReportShare_Report REFERENCES bi.BI_Report(ReportId) ON DELETE CASCADE,
    SharedWithUpn       NVARCHAR(256) NOT NULL,
    SharedByUpn         NVARCHAR(256) NOT NULL,
    SharedOn            DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_ReportShare_On DEFAULT SYSUTCDATETIME()
);

/* ---------------------------------------------------------------- Dashboards */
CREATE TABLE bi.BI_Dashboard (
    DashboardId         INT IDENTITY(1,1) CONSTRAINT PK_BI_Dashboard PRIMARY KEY,
    ApplicationId       INT           NOT NULL CONSTRAINT FK_BI_Dashboard_App REFERENCES bi.BI_Application(ApplicationId),
    Name                NVARCHAR(200) NOT NULL,
    Description         NVARCHAR(1000) NULL,
    OwnerUpn            NVARCHAR(256) NOT NULL,
    IsStandard          BIT           NOT NULL CONSTRAINT DF_BI_Dashboard_Standard DEFAULT 0,
    FiltersJson         NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BI_Dashboard_Filters DEFAULT '[]' CONSTRAINT CK_BI_Dashboard_Json CHECK (ISJSON(FiltersJson) = 1),
    CreatedOn           DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_Dashboard_Created DEFAULT SYSUTCDATETIME(),
    ModifiedOn          DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_Dashboard_Modified DEFAULT SYSUTCDATETIME()
);

/*  Config is the widget JSON (dataset query, axes, aggregation, colours, refresh interval). */
CREATE TABLE bi.BI_Widget (
    WidgetId            INT IDENTITY(1,1) CONSTRAINT PK_BI_Widget PRIMARY KEY,
    DashboardId         INT           NOT NULL CONSTRAINT FK_BI_Widget_Dashboard REFERENCES bi.BI_Dashboard(DashboardId) ON DELETE CASCADE,
    WidgetType          NVARCHAR(30)  NOT NULL,          -- kpi | bar | line | pie | grid | heatmap | pivot | aiInsights | text
    Title               NVARCHAR(200) NOT NULL,
    Config              NVARCHAR(MAX) NOT NULL CONSTRAINT CK_BI_Widget_Json CHECK (ISJSON(Config) = 1)
);

CREATE TABLE bi.BI_WidgetLayout (
    WidgetLayoutId      INT IDENTITY(1,1) CONSTRAINT PK_BI_WidgetLayout PRIMARY KEY,
    WidgetId            INT           NOT NULL CONSTRAINT FK_BI_WidgetLayout_Widget REFERENCES bi.BI_Widget(WidgetId) ON DELETE CASCADE,
    Breakpoint          NVARCHAR(10)  NOT NULL CONSTRAINT DF_BI_WidgetLayout_Bp DEFAULT 'lg',
    X                   INT           NOT NULL,
    Y                   INT           NOT NULL,
    W                   INT           NOT NULL,
    H                   INT           NOT NULL,
    CONSTRAINT UQ_BI_WidgetLayout UNIQUE (WidgetId, Breakpoint)
);

/* ---------------------------------------------------------------- Subscriptions and alerts */
CREATE TABLE bi.BI_Subscription (
    SubscriptionId      INT IDENTITY(1,1) CONSTRAINT PK_BI_Subscription PRIMARY KEY,
    ReportId            INT           NOT NULL CONSTRAINT FK_BI_Subscription_Report REFERENCES bi.BI_Report(ReportId),
    OwnerUpn            NVARCHAR(256) NOT NULL,          -- report runs under this user's security
    CronExpression      NVARCHAR(100) NOT NULL,          -- Quartz cron
    Format              NVARCHAR(10)  NOT NULL CONSTRAINT DF_BI_Subscription_Format DEFAULT 'xlsx',
    RecipientsJson      NVARCHAR(MAX) NOT NULL,
    IsActive            BIT           NOT NULL CONSTRAINT DF_BI_Subscription_Active DEFAULT 1,
    LastRunOn           DATETIME2(0)  NULL
);

CREATE TABLE bi.BI_Alert (
    AlertId             INT IDENTITY(1,1) CONSTRAINT PK_BI_Alert PRIMARY KEY,
    DatasetId           INT           NOT NULL CONSTRAINT FK_BI_Alert_Dataset REFERENCES bi.BI_Dataset(DatasetId),
    OwnerUpn            NVARCHAR(256) NOT NULL,
    Name                NVARCHAR(200) NOT NULL,
    RuleJson            NVARCHAR(MAX) NOT NULL CONSTRAINT CK_BI_Alert_Json CHECK (ISJSON(RuleJson) = 1),
    CronExpression      NVARCHAR(100) NOT NULL,
    IsActive            BIT           NOT NULL CONSTRAINT DF_BI_Alert_Active DEFAULT 1,
    LastTriggeredOn     DATETIME2(0)  NULL
);

/* ---------------------------------------------------------------- AI (Jennifer) */
CREATE TABLE bi.BI_AIConversation (
    ConversationId      UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_BI_AIConversation PRIMARY KEY,
    UserPrincipalName   NVARCHAR(256) NOT NULL,
    ApplicationId       INT           NULL,
    StartedOn           DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_AIConversation_Started DEFAULT SYSUTCDATETIME()
);

/*  Every AI interaction is audited: the question, the structured plan the model produced,
    whether validation passed, and the row count returned under the user's security.        */
CREATE TABLE bi.BI_AIQueryLog (
    AIQueryLogId        BIGINT IDENTITY(1,1) CONSTRAINT PK_BI_AIQueryLog PRIMARY KEY,
    ConversationId      UNIQUEIDENTIFIER NULL,
    UserPrincipalName   NVARCHAR(256) NOT NULL,
    Question            NVARCHAR(2000) NOT NULL,
    StructuredQuery     NVARCHAR(MAX) NULL,
    Outcome             NVARCHAR(20)  NOT NULL,          -- Answered | Clarify | Denied | Error
    Detail              NVARCHAR(2000) NULL,
    ResultRowCount      INT           NULL,
    LoggedOn            DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_AIQueryLog_On DEFAULT SYSUTCDATETIME()
);

CREATE TABLE bi.BI_AIFeedback (
    AIFeedbackId        BIGINT IDENTITY(1,1) CONSTRAINT PK_BI_AIFeedback PRIMARY KEY,
    AIQueryLogId        BIGINT        NOT NULL CONSTRAINT FK_BI_AIFeedback_Log REFERENCES bi.BI_AIQueryLog(AIQueryLogId),
    UserPrincipalName   NVARCHAR(256) NOT NULL,
    Rating              TINYINT       NOT NULL,          -- 1 = helpful, 0 = not helpful
    Comment             NVARCHAR(1000) NULL,
    CreatedOn           DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_AIFeedback_On DEFAULT SYSUTCDATETIME()
);

/* ---------------------------------------------------------------- Audit */
CREATE TABLE bi.BI_AuditLog (
    AuditLogId          BIGINT IDENTITY(1,1) CONSTRAINT PK_BI_AuditLog PRIMARY KEY,
    UserPrincipalName   NVARCHAR(256) NOT NULL,
    Action              NVARCHAR(50)  NOT NULL,          -- Query | Export | ReportSave | DashboardSave | AccessDenied | AIQuery
    DatasetKey          NVARCHAR(100) NULL,
    Detail              NVARCHAR(MAX) NULL,
    LoggedOn            DATETIME2(0)  NOT NULL CONSTRAINT DF_BI_AuditLog_On DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_BI_AuditLog_User ON bi.BI_AuditLog(UserPrincipalName, LoggedOn);
GO
