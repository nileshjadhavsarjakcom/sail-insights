"""Jennifer's orchestration: identify dataset -> plan -> validate -> execute via API -> explain."""

import logging
from datetime import date

from .config import Settings
from .models import AskRequest, AskResponse
from .narrator import build_references, narrate
from .planner import AzureOpenAIPlanner, Planner, PlanningContext, RulePlanner
from .planner.rule_planner import restricted_mention
from .sail_api import SailApiClient, SailApiError
from .validator import validate_plan

logger = logging.getLogger(__name__)


def create_planner(settings: Settings) -> Planner:
    return AzureOpenAIPlanner(settings) if settings.llm_enabled else RulePlanner()


async def answer(request: AskRequest, api: SailApiClient, planner: Planner, settings: Settings, today: date | None = None) -> AskResponse:
    today = today or date.today()

    # 1. Identify the user's authorised datasets (the API returns only those they can access).
    try:
        datasets = await api.list_datasets(request.application_key)
    except SailApiError as e:
        return AskResponse(outcome="denied" if e.status_code == 403 else "error", answer=e.message)
    if not datasets:
        return AskResponse(outcome="denied", answer="You do not have access to any datasets in this application.")

    dataset_key = request.dataset_key or datasets[0]["datasetKey"]
    if dataset_key not in {d["datasetKey"] for d in datasets}:
        return AskResponse(outcome="denied", answer="You do not have access to that dataset.")

    catalogue = await api.get_catalogue(dataset_key)

    # 2. Explain restrictions up front instead of answering a different question.
    restricted = restricted_mention(request.question, catalogue)
    if restricted:
        return AskResponse(
            outcome="denied",
            answer=f"Your access does not include **{restricted}**, so I can't answer that. "
            f"I can help with: {', '.join(m.label for m in catalogue.measures)}.",
            planner=planner.name,
        )

    # 3. Plan (structured, no SQL) and validate against the user's catalogue.
    plan = await planner.plan(PlanningContext(request.question, catalogue, today, settings.max_rows))
    validation = validate_plan(plan, catalogue, settings.max_rows)
    if not validation.ok:
        return AskResponse(outcome="clarify", answer=" ".join(validation.errors), plan=plan, planner=planner.name)

    # 4. Execute through the semantic layer as the user (row/column/measure security re-applied).
    try:
        result = await api.run_query(plan.to_query_request())
    except SailApiError as e:
        outcome = "denied" if e.status_code == 403 else "clarify" if e.status_code == 400 else "error"
        return AskResponse(outcome=outcome, answer=e.message, plan=plan, planner=planner.name)

    # 5. Explain, with data references, applied filters and calculation basis.
    text, actions = narrate(plan, catalogue, result)
    return AskResponse(
        outcome="answered",
        answer=text,
        plan=plan,
        result=result,
        references=build_references(plan, catalogue, result),
        suggested_actions=actions,
        planner=planner.name,
    )
