using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Semantic;

namespace SAIL.Insights.Api.Tests;

public class SemanticQueryCompilerTests
{
    private static readonly DatasetMetadata Booking = TestData.BookingDataset();

    private static DatasetSecurity Management => new() { HasAccess = true, UnrestrictedRows = true, CanExport = true, CanUseAI = true };

    private static DatasetSecurity SalesExecutive => new()
    {
        HasAccess = true,
        RowRules = [new RowSecurityRule("customerCode", ["C001", "C003"], "Assigned customers")],
        RestrictedKeys = DatasetSecurity.ExpandRestrictions(Booking, ["directCost", "carrierBuyRate"]),
    };

    private static QueryRequest Query(string[] dims, string[] measures, QueryFilter[]? filters = null) => new()
    {
        DatasetKey = "booking-performance",
        Dimensions = dims,
        Measures = measures,
        Filters = filters ?? [],
    };

    [Fact]
    public void Produces_parameterised_select_against_the_approved_source()
    {
        var q = SemanticQueryCompiler.Compile(Booking, Management,
            Query(["customerName"], ["totalTeus"], [new QueryFilter { Field = "country", Operator = "in", Values = ["India", "UAE"] }]));

        Assert.StartsWith("SELECT TOP (@__top) [t].[CustomerName] AS [customerName]", q.Sql);
        Assert.Contains("FROM [dw].[vw_BookingPerformance] AS [t]", q.Sql);
        Assert.Contains("[t].[Country] IN (@f0_0, @f0_1)", q.Sql);
        Assert.Contains("GROUP BY [t].[CustomerName]", q.Sql);
        Assert.DoesNotContain("India", q.Sql);
        Assert.Equal("India", q.Parameters["f0_0"]);
    }

    [Fact]
    public void Filter_values_are_never_concatenated_into_sql()
    {
        var injection = "x'); DROP TABLE bi.BI_User; --";
        var q = SemanticQueryCompiler.Compile(Booking, Management,
            Query(["customerName"], ["bookingCount"], [new QueryFilter { Field = "customerName", Operator = "contains", Values = [injection] }]));

        Assert.DoesNotContain("DROP", q.Sql);
        Assert.Contains("LIKE @f0_0 ESCAPE", q.Sql);
    }

    [Fact]
    public void Unknown_fields_and_hidden_source_columns_are_rejected()
    {
        Assert.Throws<QueryValidationException>(() => SemanticQueryCompiler.Compile(Booking, Management, Query(["CustomerName; DROP"], [])));
        // Hidden source columns are only reachable through approved measures.
        Assert.Throws<QueryValidationException>(() => SemanticQueryCompiler.Compile(Booking, Management, Query(["directCost"], [])));
        Assert.Throws<QueryValidationException>(() => SemanticQueryCompiler.Compile(Booking, Management, Query([], ["SUM(DirectCost)"])));
    }

    [Fact]
    public void Row_security_is_always_applied_for_restricted_users()
    {
        var q = SemanticQueryCompiler.Compile(Booking, SalesExecutive, Query(["customerName"], ["totalTeus"]));

        Assert.Contains("[t].[CustomerCode] IN (@r0_0, @r0_1)", q.Sql);
        Assert.Equal("C001", q.Parameters["r0_0"]);
        Assert.Contains("Customer Code in (C001, C003)", q.Security.RowFilters);
    }

    [Fact]
    public void User_filters_cannot_widen_row_security()
    {
        var q = SemanticQueryCompiler.Compile(Booking, SalesExecutive,
            Query(["customerName"], ["totalTeus"], [new QueryFilter { Field = "customerCode", Operator = "in", Values = ["C002"] }]));

        // Both predicates are AND-ed: the user filter can only narrow.
        Assert.Contains("([t].[CustomerCode] IN (@r0_0, @r0_1)) AND ([t].[CustomerCode] IN (@f0_0))", q.Sql);
    }

    [Fact]
    public void Access_without_row_rules_fails_closed()
    {
        var noRows = new DatasetSecurity { HasAccess = true };
        var q = SemanticQueryCompiler.Compile(Booking, noRows, Query(["customerName"], ["totalTeus"]));
        Assert.Contains("(1 = 0)", q.Sql);
    }

    [Fact]
    public void Denying_a_source_field_denies_every_measure_derived_from_it()
    {
        Assert.Contains("grossProfit", SalesExecutive.RestrictedKeys);
        Assert.Contains("totalCost", SalesExecutive.RestrictedKeys);
        Assert.Contains("profitMargin", SalesExecutive.RestrictedKeys);
        Assert.DoesNotContain("freightRevenue", SalesExecutive.RestrictedKeys);

        var ex = Assert.Throws<AccessDeniedException>(() =>
            SemanticQueryCompiler.Compile(Booking, SalesExecutive, Query(["customerName"], ["freightRevenue", "grossProfit"])));
        Assert.Contains("Gross Profit", ex.Message);
        Assert.Equal(["grossProfit"], ex.RestrictedKeys);
    }

    [Fact]
    public void No_dataset_access_is_denied()
    {
        Assert.Throws<AccessDeniedException>(() =>
            SemanticQueryCompiler.Compile(Booking, DatasetSecurity.NoAccess, Query(["customerName"], ["totalTeus"])));
    }

    [Fact]
    public void Limit_is_capped_by_dataset_maximum_and_sort_must_be_selected()
    {
        var q = SemanticQueryCompiler.Compile(Booking, Management, Query(["customerName"], ["totalTeus"]) with { Limit = 1_000_000 });
        Assert.Equal(Booking.MaxRows, q.Limit);
        Assert.Equal(Booking.MaxRows + 1, q.Parameters["__top"]);

        Assert.Throws<QueryValidationException>(() => SemanticQueryCompiler.Compile(Booking, Management,
            Query(["customerName"], ["totalTeus"]) with { Sort = [new QuerySort { Key = "grossProfit" }] }));
    }

    [Fact]
    public void Typed_values_are_validated()
    {
        Assert.Throws<QueryValidationException>(() => SemanticQueryCompiler.Compile(Booking, Management,
            Query(["customerName"], ["totalTeus"], [new QueryFilter { Field = "bookingDate", Operator = "gte", Values = ["yesterday"] }])));

        var q = SemanticQueryCompiler.Compile(Booking, Management,
            Query(["customerName"], ["totalTeus"], [new QueryFilter { Field = "bookingDate", Operator = "between", Values = ["2026-04-01", "2027-03-31"] }]));
        Assert.Equal(new DateTime(2026, 4, 1), q.Parameters["f0_0"]);
    }
}
