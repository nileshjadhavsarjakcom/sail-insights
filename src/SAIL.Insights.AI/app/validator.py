"""
Validates a planner's QueryPlan against the user's catalogue BEFORE anything is executed.

This is the first of two gates. The second is the .NET semantic compiler, which re-checks
everything under the user's security and is the authoritative one. Jennifer never produces or
runs SQL; an invalid plan becomes a clarification, never a "best effort" query.
"""

from dataclasses import dataclass, field

from .models import Catalogue, QueryPlan

MAX_DIMENSIONS = 3
MAX_MEASURES = 6
MAX_FILTERS = 10
MAX_VALUES = 50
MAX_VALUE_LENGTH = 200


@dataclass
class ValidationResult:
    ok: bool
    errors: list[str] = field(default_factory=list)


def validate_plan(plan: QueryPlan, catalogue: Catalogue, max_rows: int) -> ValidationResult:
    errors: list[str] = []

    if plan.intent != "query":
        return ValidationResult(False, [plan.clarification or "I need more detail to answer that."])

    if plan.dataset_key != catalogue.dataset_key:
        errors.append("The plan refers to a dataset you cannot access.")

    field_keys = {f.key for f in catalogue.fields}
    measure_keys = {m.key for m in catalogue.measures}

    if not plan.measures:
        errors.append("No measure was identified.")
    if len(plan.dimensions) > MAX_DIMENSIONS:
        errors.append(f"At most {MAX_DIMENSIONS} groupings are supported.")
    if len(plan.measures) > MAX_MEASURES:
        errors.append(f"At most {MAX_MEASURES} measures are supported.")
    if len(plan.filters) > MAX_FILTERS:
        errors.append("Too many filters.")

    for key in plan.dimensions:
        if key not in field_keys:
            errors.append(f"'{key}' is not an available field.")
    for key in plan.measures:
        if key not in measure_keys:
            errors.append(f"'{key}' is not an available measure.")
    for f in plan.filters:
        if f.field not in field_keys:
            errors.append(f"'{f.field}' cannot be filtered.")
        if not f.values or len(f.values) > MAX_VALUES:
            errors.append(f"Filter on '{f.field}' has an invalid number of values.")
        if any(len(v) > MAX_VALUE_LENGTH for v in f.values):
            errors.append(f"Filter on '{f.field}' has a value that is too long.")
    selected = set(plan.dimensions) | set(plan.measures)
    for s in plan.sort:
        if s.key not in selected:
            errors.append(f"Cannot sort by '{s.key}'.")

    if plan.limit is not None and not 1 <= plan.limit <= max_rows:
        errors.append(f"Row limit must be between 1 and {max_rows}.")

    return ValidationResult(not errors, errors)
