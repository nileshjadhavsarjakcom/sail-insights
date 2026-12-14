using SAIL.Insights.Api.Metadata;

namespace SAIL.Insights.Api.Tests;

internal static class TestData
{
    public static DatasetMetadata BookingDataset()
    {
        FieldMetadata Dim(string key, string label, string column, string type = "string") => new(key, label, column, type, "Dimension", null, null);
        FieldMetadata Hidden(string key, string column) => new(key, key, column, "number", "Hidden", null, null);
        MeasureMetadata Measure(string key, string label, string expr, string? requires) => new(key, label, expr, requires, "number", label, null, "HOD");

        var fields = new[]
        {
            Dim("bookingDate", "Booking Date", "BookingDate", "date"),
            Dim("customerCode", "Customer Code", "CustomerCode"),
            Dim("customerName", "Customer Name", "CustomerName"),
            Dim("country", "Country", "Country"),
            Hidden("bookingId", "BookingId"),
            Hidden("teus", "Teus"),
            Hidden("revenueAmount", "FreightRevenue"),
            Hidden("directCost", "DirectCost"),
            Hidden("carrierBuyRate", "CarrierBuyRate"),
        };
        var measures = new[]
        {
            Measure("bookingCount", "Booking Count", "COUNT(DISTINCT [t].[BookingId])", "bookingId"),
            Measure("totalTeus", "Total TEUs", "SUM([t].[Teus])", "teus"),
            Measure("freightRevenue", "Freight Revenue", "SUM([t].[FreightRevenue])", "revenueAmount"),
            Measure("totalCost", "Total Cost", "SUM([t].[DirectCost])", "directCost"),
            Measure("grossProfit", "Gross Profit", "SUM([t].[FreightRevenue] - [t].[DirectCost])", "revenueAmount,directCost"),
            Measure("profitMargin", "Profit Margin %", "SUM([t].[FreightRevenue] - [t].[DirectCost]) * 100.0 / NULLIF(SUM([t].[FreightRevenue]), 0)", "revenueAmount,directCost"),
            Measure("avgCarrierBuyRate", "Average Carrier Buy Rate", "AVG([t].[CarrierBuyRate])", "carrierBuyRate"),
        };

        return new DatasetMetadata
        {
            DatasetId = 1,
            ApplicationId = 3,
            ApplicationKey = "booking",
            DatasetKey = "booking-performance",
            Name = "Booking Performance",
            SourceSchema = "dw",
            SourceObject = "vw_BookingPerformance",
            MaxRows = 10000,
            Fields = fields.ToDictionary(f => f.FieldKey),
            Measures = measures.ToDictionary(m => m.MeasureKey),
        };
    }
}
