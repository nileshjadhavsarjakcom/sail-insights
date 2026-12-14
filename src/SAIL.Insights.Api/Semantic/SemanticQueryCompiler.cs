using System.Globalization;
using System.Text;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;

namespace SAIL.Insights.Api.Semantic;

public sealed record CompiledQuery(
    string Sql,
    IReadOnlyDictionary<string, object> Parameters,
    IReadOnlyList<ResultColumn> Columns,
    int Limit,
    AppliedSecurity Security,
    IReadOnlyList<MeasureReference> MeasureDefinitions);

/// <summary>
/// Turns a <see cref="QueryRequest"/> into parameterised, read-only T-SQL.
///
/// Guarantees:
///  * Only SELECT statements are produced, against the dataset's single approved source object.
///  * Identifiers come exclusively from metadata (never from the request) and are bracket-quoted.
///  * Every user-supplied value is a SQL parameter; nothing from the request is concatenated.
///  * Measure expressions come only from approved BI_Measure rows.
///  * Row security predicates are always appended; column / measure security rejects the request.
/// </summary>
public static class SemanticQueryCompiler
{
    public const int MaxDimensions = 6;
    public const int MaxMeasures = 20;
    public const int MaxFilters = 25;
    public const int MaxFilterValues = 500;
    public const int MaxStringValueLength = 200;
    public const int DefaultLimit = 1000;

    private static readonly HashSet<string> Operators =
        ["eq", "neq", "in", "notIn", "gt", "gte", "lt", "lte", "between", "contains"];

    public static CompiledQuery Compile(DatasetMetadata dataset, DatasetSecurity security, QueryRequest request)
    {
        if (!security.HasAccess)
            throw new AccessDeniedException($"You do not have access to the dataset '{dataset.Name}'.");
        if (!string.Equals(request.DatasetKey, dataset.DatasetKey, StringComparison.Ordinal))
            throw new QueryValidationException("Dataset key does not match.");

        var dimensions = request.Dimensions.Distinct(StringComparer.Ordinal).ToList();
        var measures = request.Measures.Distinct(StringComparer.Ordinal).ToList();

        if (dimensions.Count == 0 && measures.Count == 0)
            throw new QueryValidationException("Select at least one field or measure.");
        if (dimensions.Count > MaxDimensions) throw new QueryValidationException($"At most {MaxDimensions} fields can be grouped.");
        if (measures.Count > MaxMeasures) throw new QueryValidationException($"At most {MaxMeasures} measures can be selected.");
        if (request.Filters.Count > MaxFilters) throw new QueryValidationException($"At most {MaxFilters} filters are allowed.");

        // ---- Column / measure-level security: refuse rather than silently drop, so the user knows why.
        var referenced = dimensions.Concat(measures).Concat(request.Filters.Select(f => f.Field)).ToList();
        var restricted = referenced.Where(security.IsRestricted).Distinct().ToList();
        if (restricted.Count > 0)
        {
            var labels = restricted.Select(k => Label(dataset, k));
            throw new AccessDeniedException($"You are not permitted to view: {string.Join(", ", labels)}.", restricted);
        }

        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var columns = new List<ResultColumn>();
        var select = new List<string>();
        var groupBy = new List<string>();

        foreach (var key in dimensions)
        {
            var field = RequireDimension(dataset, key);
            var column = Column(field);
            select.Add($"{column} AS {Quote(field.FieldKey)}");
            groupBy.Add(column);
            columns.Add(new ResultColumn(field.FieldKey, field.DisplayName, "dimension", field.DataType, null));
        }

        var measureRefs = new List<MeasureReference>();
        foreach (var key in measures)
        {
            if (!dataset.Measures.TryGetValue(key, out var measure))
                throw new QueryValidationException($"Unknown measure '{key}'.");
            select.Add($"{measure.Expression} AS {Quote(measure.MeasureKey)}");
            columns.Add(new ResultColumn(measure.MeasureKey, measure.DisplayName, "measure", "number", measure.Format));
            measureRefs.Add(new MeasureReference(measure.MeasureKey, measure.DisplayName, measure.BusinessDefinition, measure.ApprovedBy));
        }

        // ---- WHERE: row security first (always), then user filters.
        var where = new List<string>();
        var rowFilterDescriptions = new List<string>();
        AppendRowSecurity(dataset, security, where, parameters, rowFilterDescriptions);

        var filterIndex = 0;
        foreach (var filter in request.Filters)
        {
            where.Add(CompileFilter(dataset, filter, $"f{filterIndex++}", parameters));
        }

        // ---- ORDER BY: only selected keys, referenced by alias.
        var selectedKeys = new HashSet<string>(dimensions.Concat(measures), StringComparer.Ordinal);
        var orderBy = new List<string>();
        foreach (var sort in request.Sort)
        {
            if (!selectedKeys.Contains(sort.Key))
                throw new QueryValidationException($"Cannot sort by '{sort.Key}' because it is not selected.");
            var direction = sort.Direction.Equals("desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
            orderBy.Add($"{Quote(sort.Key)} {direction}");
        }
        if (orderBy.Count == 0 && dimensions.Count > 0) orderBy.Add($"{Quote(dimensions[0])} ASC");

        var limit = Math.Clamp(request.Limit ?? DefaultLimit, 1, dataset.MaxRows);
        // Fetch one extra row to detect truncation.
        parameters["__top"] = limit + 1;

        var sql = new StringBuilder();
        sql.Append("SELECT TOP (@__top) ").AppendJoin(", ", select);
        sql.Append(" FROM ").Append(Quote(dataset.SourceSchema)).Append('.').Append(Quote(dataset.SourceObject)).Append(" AS [t]");
        if (where.Count > 0) sql.Append(" WHERE ").AppendJoin(" AND ", where.Select(w => $"({w})"));
        if (groupBy.Count > 0) sql.Append(" GROUP BY ").AppendJoin(", ", groupBy);
        if (orderBy.Count > 0) sql.Append(" ORDER BY ").AppendJoin(", ", orderBy);
        sql.Append(" OPTION (MAXDOP 4)");

        var restrictedVisible = security.RestrictedKeys
            .Where(k => dataset.Measures.ContainsKey(k) || (dataset.Fields.TryGetValue(k, out var f) && f.IsDimension))
            .ToList();

        return new CompiledQuery(sql.ToString(), parameters, columns, limit,
            new AppliedSecurity(rowFilterDescriptions, restrictedVisible), measureRefs);
    }

    private static void AppendRowSecurity(DatasetMetadata dataset, DatasetSecurity security, List<string> where,
        Dictionary<string, object> parameters, List<string> descriptions)
    {
        if (security.UnrestrictedRows) return;

        // Fail closed: a user with dataset access but no row rules and no unrestricted flag sees nothing.
        if (security.RowRules.Count == 0)
        {
            where.Add("1 = 0");
            descriptions.Add("No rows granted");
            return;
        }

        var ruleIndex = 0;
        foreach (var group in security.RowRules.GroupBy(r => r.FieldKey, StringComparer.Ordinal))
        {
            if (!dataset.Fields.TryGetValue(group.Key, out var field))
            {
                where.Add("1 = 0");
                descriptions.Add($"Invalid row rule on '{group.Key}'");
                continue;
            }

            var values = group.SelectMany(r => r.Values).Distinct(StringComparer.Ordinal).ToList();
            if (values.Count == 0)
            {
                where.Add("1 = 0");
                continue;
            }

            var names = new List<string>();
            foreach (var value in values)
            {
                var name = $"r{ruleIndex}_{names.Count}";
                parameters[name] = ConvertValue(field, value);
                names.Add("@" + name);
            }
            where.Add($"{Column(field)} IN ({string.Join(", ", names)})");
            descriptions.Add($"{field.DisplayName} in ({string.Join(", ", values)})");
            ruleIndex++;
        }
    }

    private static string CompileFilter(DatasetMetadata dataset, QueryFilter filter, string prefix, Dictionary<string, object> parameters)
    {
        var field = RequireDimension(dataset, filter.Field);
        if (!Operators.Contains(filter.Operator))
            throw new QueryValidationException($"Unsupported operator '{filter.Operator}'.");
        if (filter.Values.Count == 0)
            throw new QueryValidationException($"Filter on '{field.DisplayName}' has no values.");
        if (filter.Values.Count > MaxFilterValues)
            throw new QueryValidationException($"Filter on '{field.DisplayName}' has too many values.");

        var column = Column(field);
        string Param(int i, object value)
        {
            var name = $"{prefix}_{i}";
            parameters[name] = value;
            return "@" + name;
        }

        object Single() => filter.Values.Count == 1
            ? ConvertValue(field, filter.Values[0])
            : throw new QueryValidationException($"Operator '{filter.Operator}' takes exactly one value.");

        switch (filter.Operator)
        {
            case "eq": return $"{column} = {Param(0, Single())}";
            case "neq": return $"{column} <> {Param(0, Single())}";
            case "gt": return $"{column} > {Param(0, Single())}";
            case "gte": return $"{column} >= {Param(0, Single())}";
            case "lt": return $"{column} < {Param(0, Single())}";
            case "lte": return $"{column} <= {Param(0, Single())}";
            case "in":
            case "notIn":
                var names = filter.Values.Select((v, i) => Param(i, ConvertValue(field, v)));
                return $"{column} {(filter.Operator == "in" ? "IN" : "NOT IN")} ({string.Join(", ", names)})";
            case "between":
                if (filter.Values.Count != 2) throw new QueryValidationException("'between' takes exactly two values.");
                return $"{column} BETWEEN {Param(0, ConvertValue(field, filter.Values[0]))} AND {Param(1, ConvertValue(field, filter.Values[1]))}";
            case "contains":
                if (field.DataType != "string") throw new QueryValidationException("'contains' applies to text fields only.");
                var text = (string)Single();
                var escaped = text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
                return $"{column} LIKE {Param(0, "%" + escaped + "%")} ESCAPE '\\'";
            default:
                throw new QueryValidationException($"Unsupported operator '{filter.Operator}'.");
        }
    }

    private static FieldMetadata RequireDimension(DatasetMetadata dataset, string key)
    {
        if (!dataset.Fields.TryGetValue(key, out var field) || !field.IsDimension)
            throw new QueryValidationException($"Unknown field '{key}'.");
        return field;
    }

    private static object ConvertValue(FieldMetadata field, string value)
    {
        switch (field.DataType)
        {
            case "number":
                if (decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)) return number;
                throw new QueryValidationException($"'{field.DisplayName}' expects a number.");
            case "date":
                if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    return date.ToDateTime(TimeOnly.MinValue);
                throw new QueryValidationException($"'{field.DisplayName}' expects a date in yyyy-MM-dd format.");
            default:
                if (value.Length > MaxStringValueLength)
                    throw new QueryValidationException($"Value for '{field.DisplayName}' is too long.");
                return value;
        }
    }

    private static string Column(FieldMetadata field) => $"[t].{Quote(field.SourceColumn)}";

    internal static string Quote(string identifier) => "[" + identifier.Replace("]", "]]") + "]";

    private static string Label(DatasetMetadata dataset, string key) =>
        dataset.Measures.TryGetValue(key, out var m) ? m.DisplayName
        : dataset.Fields.TryGetValue(key, out var f) ? f.DisplayName
        : key;
}
