"""Turns a query result into Jennifer's answer, always citing data, filters and calculation basis."""

from decimal import Decimal
from typing import Any

from .models import Catalogue, QueryPlan, Reference


def format_value(value: Any, fmt: str | None) -> str:
    if value is None:
        return "-"
    try:
        n = Decimal(str(value))
    except Exception:
        return str(value)
    if fmt == "percent":
        return f"{n:.2f}%"
    if fmt == "currency":
        sign = "-" if n < 0 else ""
        a = abs(n)
        if a >= Decimal("10000000"):
            return f"{sign}₹{a / Decimal('10000000'):.2f} Cr"
        if a >= Decimal("100000"):
            return f"{sign}₹{a / Decimal('100000'):.2f} L"
        return f"{sign}₹{a:,.0f}"
    return f"{n:,.0f}" if n == n.to_integral_value() else f"{n:,.2f}"


def _labels(catalogue: Catalogue) -> dict[str, str]:
    return {**{f.key: f.label for f in catalogue.fields}, **{m.key: m.label for m in catalogue.measures}}


def describe_filters(plan: QueryPlan, catalogue: Catalogue) -> list[str]:
    labels = _labels(catalogue)
    return [f"{labels.get(f.field, f.field)} {f.operator} {', '.join(f.values)}" for f in plan.filters]


def build_references(plan: QueryPlan, catalogue: Catalogue, result: dict[str, Any]) -> Reference:
    security = result.get("security", {}) or {}
    return Reference(
        dataset=catalogue.name,
        filters=describe_filters(plan, catalogue),
        security=list(security.get("rowFilters", []) or []),
        calculations=list(result.get("measureDefinitions", []) or []),
    )


def narrate(plan: QueryPlan, catalogue: Catalogue, result: dict[str, Any]) -> tuple[str, list[str]]:
    columns = {c["key"]: c for c in result.get("columns", [])}
    rows: list[dict[str, Any]] = result.get("rows", [])
    labels = _labels(catalogue)
    filters = describe_filters(plan, catalogue)
    scope = f" ({'; '.join(filters)})" if filters else ""

    if not rows:
        return f"I found no data for that question{scope} within the data you are permitted to see.", ["Ask Follow-up"]

    main = plan.measures[0]
    main_fmt = columns.get(main, {}).get("format")

    if not plan.dimensions:
        parts = [f"**{labels.get(m, m)}**: {format_value(rows[0].get(m), columns.get(m, {}).get('format'))}" for m in plan.measures]
        answer = "Here is what I found" + scope + ": " + ", ".join(parts) + "."
        return answer, ["Add to Dashboard", "Create Chart", "Ask Follow-up"]

    dim = plan.dimensions[0]
    if dim == "bookingMonth" and len(rows) >= 2:
        first, last = rows[0], rows[-1]
        answer = (
            f"{labels.get(main, main)} by month{scope}: {format_value(first.get(main), main_fmt)} in {first.get(dim)} "
            f"and {format_value(last.get(main), main_fmt)} in {last.get(dim)}, across {len(rows)} months."
        )
    else:
        leader = rows[0]
        answer = (
            f"I found {len(rows)} {labels.get(dim, dim).lower()} result(s){scope}. "
            f"**{leader.get(dim)}** leads with {labels.get(main, main)} of {format_value(leader.get(main), main_fmt)}."
        )
        negatives = [r for r in rows for m in plan.measures if isinstance(r.get(m), (int, float)) and r.get(m) < 0]
        if negatives:
            answer += f" {len(negatives)} result(s) show negative values and may need review."

    # A "top N" question is meant to be cut off; only flag truncation of open-ended questions.
    if result.get("truncated") and (plan.limit is None or plan.limit >= 100):
        answer += " The result was limited; refine the question for more detail."
    return answer, ["View Transactions", "Create Chart", "Save Report", "Add to Dashboard", "Ask Follow-up"]
