"""
Deterministic planner used when no LLM is configured (and as a safe fallback).

It maps business vocabulary from the user's catalogue (labels and HOD-approved synonyms) to
field and measure keys. It is intentionally simple; the Azure OpenAI planner handles richer
language, but both produce the same validated QueryPlan.
"""

import re

from ..models import Catalogue, QueryFilter, QueryPlan, QuerySort
from .base import PlanningContext, financial_year, month_key, previous_month

# Known dimension values for the pilot. In production this comes from a dimension-value index
# (vector search over business metadata), refreshed by the data engineering pipelines.
KNOWN_VALUES: dict[str, tuple[str, str]] = {
    "india": ("country", "India"),
    "uae": ("country", "UAE"),
    "singapore": ("country", "Singapore"),
    "mumbai": ("businessLocation", "Mumbai"),
    "chennai": ("businessLocation", "Chennai"),
    "delhi": ("businessLocation", "Delhi"),
    "dubai": ("businessLocation", "Dubai"),
    "export": ("tradeDirection", "Export"),
    "exports": ("tradeDirection", "Export"),
    "import": ("tradeDirection", "Import"),
    "imports": ("tradeDirection", "Import"),
}

SENSITIVE_WORDS = ["profit", "cost", "margin", "buy rate", "buying rate"]
TOP_RE = re.compile(r"\b(top|best|highest|largest)\s*(\d{1,3})?\b")
BOTTOM_RE = re.compile(r"\b(bottom|worst|lowest|smallest)\s*(\d{1,3})?\b")
PIE_WORDS = ("share", "distribution", "split", "mix", "breakdown")
MONTHLY_WORDS = ("monthly", "trend", "by month", "month wise", "month-wise", "over time")


def _normalise(text: str) -> str:
    return " " + re.sub(r"[^a-z0-9% ]+", " ", text.lower()) + " "


def _phrases(label: str, key: str, synonyms: list[str]) -> list[str]:
    items = {label.lower().replace("%", "").strip(), key.lower(), *(s.lower() for s in synonyms)}
    return sorted((p for p in items if p), key=len, reverse=True)


def _match(text: str, candidates: dict[str, list[str]]) -> tuple[list[str], str]:
    """Longest-phrase-first matching; matched text is blanked so 'profit margin' is not also 'profit'."""
    ordered = sorted(((p, k) for k, ps in candidates.items() for p in ps), key=lambda x: len(x[0]), reverse=True)
    found: list[tuple[int, str]] = []
    for phrase, key in ordered:
        pattern = re.compile(rf"(?<![a-z0-9]){re.escape(phrase)}(?![a-z0-9])")
        m = pattern.search(text)
        if m and key not in (k for _, k in found):
            found.append((m.start(), key))
            text = text[: m.start()] + " " * (m.end() - m.start()) + text[m.end():]
    return [k for _, k in sorted(found)], text


def restricted_mention(question: str, catalogue: Catalogue) -> str | None:
    """Returns the restricted item the user asked about, if any (e.g. 'Gross Profit')."""
    text = _normalise(question)
    for label in catalogue.restricted:
        if f" {label.lower().replace('%', '').strip()} " in text:
            return label
    allowed_vocab = " ".join(
        " ".join([m.label.lower(), *m.synonyms]) for m in catalogue.measures
    )
    for word in SENSITIVE_WORDS:
        if f" {word}" in text and word not in allowed_vocab:
            hit = next((label for label in catalogue.restricted if word in label.lower()), None)
            if hit:
                return hit
    return None


class RulePlanner:
    name = "rules"

    async def plan(self, ctx: PlanningContext) -> QueryPlan:
        cat = ctx.catalogue
        text = _normalise(ctx.question)

        measures, text = _match(text, {m.key: _phrases(m.label, m.key, m.synonyms) for m in cat.measures})
        if not measures:
            return QueryPlan(
                intent="clarify",
                clarification="Which measure would you like to see? For example: "
                + ", ".join(m.label for m in cat.measures[:5])
                + ".",
            )

        field_keys = {f.key for f in cat.fields}
        filters: list[QueryFilter] = []
        values_by_field: dict[str, list[str]] = {}
        for word, (field, value) in KNOWN_VALUES.items():
            if field in field_keys and re.search(rf"(?<![a-z0-9]){word}(?![a-z0-9])", text):
                values_by_field.setdefault(field, [])
                if value not in values_by_field[field]:
                    values_by_field[field].append(value)
                text = re.sub(rf"(?<![a-z0-9]){word}(?![a-z0-9])", " ", text)
        filters.extend(QueryFilter(field=f, operator="in", values=v) for f, v in values_by_field.items())

        filters.extend(self._time_filters(text, ctx, field_keys))

        dimensions, _ = _match(
            text, {f.key: _phrases(f.label, f.key, f.synonyms) for f in cat.fields if f.key != "financialYear"}
        )
        is_monthly = any(w in text for w in MONTHLY_WORDS)
        if is_monthly and "bookingMonth" in field_keys and "bookingMonth" not in dimensions:
            dimensions.insert(0, "bookingMonth")
        # A month filter already pins the month; grouping by it again adds nothing.
        if not is_monthly and any(f.field == "bookingMonth" for f in filters):
            dimensions = [d for d in dimensions if d != "bookingMonth"]
        dimensions = dimensions[:2]

        sort: list[QuerySort] = []
        limit: int | None = None
        top, bottom = TOP_RE.search(text), BOTTOM_RE.search(text)
        if top or bottom:
            m = top or bottom
            limit = int(m.group(2)) if m.group(2) else 10
            sort = [QuerySort(key=measures[0], direction="desc" if top else "asc")]
            if not dimensions and "customerName" in field_keys:
                dimensions = ["customerName"]
        elif "bookingMonth" in dimensions:
            sort = [QuerySort(key="bookingMonth", direction="asc")]
        elif dimensions:
            sort = [QuerySort(key=measures[0], direction="desc")]

        if not dimensions:
            visual = "kpi"
        elif "bookingMonth" in dimensions:
            visual = "line"
        elif any(w in text for w in PIE_WORDS) and len(dimensions) == 1:
            visual = "pie"
        elif len(dimensions) == 1:
            visual = "bar"
        else:
            visual = "grid"

        return QueryPlan(
            intent="query",
            dataset_key=cat.dataset_key,
            dimensions=dimensions,
            measures=measures[:4],
            filters=filters,
            sort=sort,
            limit=min(limit or ctx.max_rows, ctx.max_rows),
            visual=visual,
        )

    @staticmethod
    def _time_filters(text: str, ctx: PlanningContext, field_keys: set[str]) -> list[QueryFilter]:
        result: list[QueryFilter] = []
        if "bookingMonth" in field_keys:
            if " this month " in text or " current month " in text:
                result.append(QueryFilter(field="bookingMonth", operator="eq", values=[month_key(ctx.today)]))
            elif " last month " in text or " previous month " in text:
                result.append(QueryFilter(field="bookingMonth", operator="eq", values=[month_key(previous_month(ctx.today))]))
        if "financialYear" in field_keys:
            if any(p in text for p in (" this year ", " this fy ", " current financial year ", " current year ", " ytd ")):
                result.append(QueryFilter(field="financialYear", operator="eq", values=[financial_year(ctx.today)]))
            elif any(p in text for p in (" last year ", " last fy ", " previous financial year ", " previous year ")):
                last = ctx.today.replace(year=ctx.today.year - 1) if not (ctx.today.month == 2 and ctx.today.day == 29) else ctx.today.replace(year=ctx.today.year - 1, day=28)
                result.append(QueryFilter(field="financialYear", operator="eq", values=[financial_year(last)]))
        return result
