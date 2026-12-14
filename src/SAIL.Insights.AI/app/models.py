"""Contracts shared between Jennifer, the .NET API and the React app (camelCase on the wire)."""

from typing import Any, Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field
from pydantic.alias_generators import to_camel


class CamelModel(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)


Operator = Literal["eq", "neq", "in", "notIn", "gt", "gte", "lt", "lte", "between", "contains"]
VisualType = Literal["kpi", "bar", "line", "pie", "grid"]


class QueryFilter(CamelModel):
    field: str
    operator: Operator
    values: list[str]


class QuerySort(CamelModel):
    key: str
    direction: Literal["asc", "desc"] = "desc"


class QueryPlan(CamelModel):
    """
    The ONLY thing a planner (rule-based or LLM) may produce. It names approved fields and
    measures by key; it never contains SQL. The .NET semantic layer compiles it into
    parameterised, read-only SQL under the user's security.
    """

    intent: Literal["query", "clarify", "unsupported"] = "query"
    dataset_key: str | None = None
    dimensions: list[str] = Field(default_factory=list)
    measures: list[str] = Field(default_factory=list)
    filters: list[QueryFilter] = Field(default_factory=list)
    sort: list[QuerySort] = Field(default_factory=list)
    limit: int | None = None
    visual: VisualType = "grid"
    title: str | None = None
    clarification: str | None = None

    def to_query_request(self) -> dict[str, Any]:
        return {
            "datasetKey": self.dataset_key,
            "dimensions": self.dimensions,
            "measures": self.measures,
            "filters": [f.model_dump(by_alias=True) for f in self.filters],
            "sort": [s.model_dump(by_alias=True) for s in self.sort],
            "limit": self.limit,
        }


class CatalogueField(CamelModel):
    key: str
    label: str
    data_type: str
    synonyms: list[str] = Field(default_factory=list)


class CatalogueMeasure(CamelModel):
    key: str
    label: str
    format: str = "number"
    definition: str = ""
    synonyms: list[str] = Field(default_factory=list)


class Catalogue(CamelModel):
    """A dataset as THIS user is allowed to see it (restricted fields/measures already removed)."""

    dataset_key: str
    name: str
    description: str | None = None
    default_date_field_key: str | None = None
    fields: list[CatalogueField]
    measures: list[CatalogueMeasure]
    restricted: list[str] = Field(default_factory=list)


class AskRequest(CamelModel):
    question: str = Field(min_length=1, max_length=2000)
    application_key: str
    dataset_key: str | None = None
    conversation_id: UUID | None = None


class Reference(CamelModel):
    dataset: str
    filters: list[str]
    security: list[str]
    calculations: list[dict[str, Any]]


class AskResponse(CamelModel):
    outcome: Literal["answered", "clarify", "denied", "error"]
    answer: str
    plan: QueryPlan | None = None
    result: dict[str, Any] | None = None
    references: Reference | None = None
    suggested_actions: list[str] = Field(default_factory=list)
    planner: str = "rules"
