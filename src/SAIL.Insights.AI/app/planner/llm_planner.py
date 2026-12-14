"""
Azure OpenAI planner.

The model sees ONLY the user's permitted catalogue (field/measure keys, labels, approved
definitions) and must answer with a JSON QueryPlan. It is never asked for SQL, never sees
connection details, and its output is validated before the .NET semantic layer compiles it.
"""

import json
import logging

from openai import AsyncAzureOpenAI
from pydantic import ValidationError

from ..config import Settings
from ..models import QueryPlan
from .base import PlanningContext, financial_year, month_key

logger = logging.getLogger(__name__)

SYSTEM_PROMPT = """You are Jennifer, the analytics planner for SAIL Insights.
Translate the user's business question into a JSON query plan over ONE dataset.

Rules:
- Use only the field keys and measure keys listed in the catalogue. Never invent keys.
- Never write SQL. Never include SQL fragments in any value.
- If the question needs data that is not in the catalogue, return intent "clarify" with a short
  clarification explaining what is available. Do not guess.
- Filters use operators: eq, neq, in, notIn, gt, gte, lt, lte, between, contains. Values are strings;
  dates are yyyy-MM-dd. bookingMonth values look like 2026-12. financialYear values look like FY2026-27
  (Indian financial year, April to March).
- For "top N" questions, sort by the main measure descending and set limit to N.
- visual: kpi (no dimensions), line (time trend), bar (ranking / comparison), pie (share of total), grid (detail).
- Respond with JSON only, matching this shape:
  {"intent":"query|clarify|unsupported","datasetKey":"...","dimensions":[],"measures":[],
   "filters":[{"field":"","operator":"in","values":[""]}],"sort":[{"key":"","direction":"desc"}],
   "limit":10,"visual":"bar","title":"","clarification":null}
"""


class AzureOpenAIPlanner:
    name = "azure-openai"

    def __init__(self, settings: Settings):
        self._deployment = settings.azure_openai_deployment
        self._client = AsyncAzureOpenAI(
            azure_endpoint=settings.azure_openai_endpoint,
            api_key=settings.azure_openai_api_key or None,
            api_version=settings.azure_openai_api_version,
        )

    async def plan(self, ctx: PlanningContext) -> QueryPlan:
        cat = ctx.catalogue
        catalogue = {
            "datasetKey": cat.dataset_key,
            "name": cat.name,
            "fields": [{"key": f.key, "label": f.label, "type": f.data_type, "synonyms": f.synonyms} for f in cat.fields],
            "measures": [{"key": m.key, "label": m.label, "definition": m.definition, "synonyms": m.synonyms} for m in cat.measures],
        }
        context = {
            "today": ctx.today.isoformat(),
            "currentMonth": month_key(ctx.today),
            "currentFinancialYear": financial_year(ctx.today),
            "maxRows": ctx.max_rows,
        }

        response = await self._client.chat.completions.create(
            model=self._deployment,
            temperature=0,
            response_format={"type": "json_object"},
            messages=[
                {"role": "system", "content": SYSTEM_PROMPT},
                {"role": "system", "content": "Catalogue: " + json.dumps(catalogue)},
                {"role": "system", "content": "Context: " + json.dumps(context)},
                {"role": "user", "content": ctx.question},
            ],
        )
        content = response.choices[0].message.content or "{}"
        try:
            return QueryPlan.model_validate_json(content)
        except ValidationError:
            logger.warning("LLM returned an invalid plan")
            return QueryPlan(intent="clarify", clarification="I could not interpret that question. Could you rephrase it?")
