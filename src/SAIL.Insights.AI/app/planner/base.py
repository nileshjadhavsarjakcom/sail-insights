from dataclasses import dataclass
from datetime import date
from typing import Protocol

from ..models import Catalogue, QueryPlan


@dataclass(frozen=True)
class PlanningContext:
    question: str
    catalogue: Catalogue
    today: date
    max_rows: int


class Planner(Protocol):
    name: str

    async def plan(self, ctx: PlanningContext) -> QueryPlan: ...


def financial_year(d: date) -> str:
    """Indian financial year label, April to March, e.g. FY2026-27."""
    start = d.year if d.month >= 4 else d.year - 1
    return f"FY{start}-{str(start + 1)[-2:]}"


def month_key(d: date) -> str:
    return f"{d.year:04d}-{d.month:02d}"


def previous_month(d: date) -> date:
    return date(d.year - 1, 12, 1) if d.month == 1 else date(d.year, d.month - 1, 1)
