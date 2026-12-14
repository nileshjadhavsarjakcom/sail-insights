"""End-to-end agent tests with the .NET API mocked at the HTTP layer."""

import json
from datetime import date

import httpx

from app.agent import answer
from app.config import Settings
from app.models import AskRequest
from app.planner import RulePlanner
from app.sail_api import SailApiClient

from .conftest import ALL_MEASURES, FIELDS, RESTRICTED_FOR_SALES_EXEC

SETTINGS = Settings(sail_api_base_url="http://api.test", azure_openai_endpoint="", azure_openai_deployment="")


def fake_api(restricted: set[str], captured: list[dict]):
    def handler(request: httpx.Request) -> httpx.Response:
        assert request.headers["X-Dev-User"] == "someone@sail.local"
        assert request.headers["X-SAIL-Origin"] == "ai"
        if request.url.path == "/api/applications/booking/datasets":
            return httpx.Response(200, json=[{"datasetKey": "booking-performance", "name": "Booking Performance"}])
        if request.url.path == "/api/datasets/booking-performance":
            return httpx.Response(200, json={
                "datasetKey": "booking-performance",
                "name": "Booking Performance",
                "fields": FIELDS,
                "measures": [m for m in ALL_MEASURES if m["key"] not in restricted],
                "restricted": [m["label"] for m in ALL_MEASURES if m["key"] in restricted],
            })
        if request.url.path == "/api/query":
            body = json.loads(request.content)
            captured.append(body)
            if set(body["measures"]) & restricted:
                return httpx.Response(403, json={"title": "You are not permitted to view: Gross Profit."})
            return httpx.Response(200, json={
                "columns": [{"key": "customerName", "label": "Customer Name", "kind": "dimension", "dataType": "string"},
                            {"key": body["measures"][0], "label": "x", "kind": "measure", "dataType": "number", "format": "currency"}],
                "rows": [{"customerName": "ABC Logistics", body["measures"][0]: 18500000},
                         {"customerName": "Ocean Transport", body["measures"][0]: -120000}],
                "rowCount": 2,
                "truncated": False,
                "security": {"rowFilters": ["Customer Code in (C001, C003)"], "restrictedKeys": []},
                "measureDefinitions": [{"key": body["measures"][0], "label": "x", "definition": "approved", "approvedBy": "HOD"}],
            })
        return httpx.Response(404)
    return httpx.MockTransport(handler)


async def ask(question: str, restricted: set[str]):
    captured: list[dict] = []
    async with SailApiClient(SETTINGS, {"X-Dev-User": "someone@sail.local"}, transport=fake_api(restricted, captured)) as api:
        response = await answer(AskRequest(question=question, applicationKey="booking"), api, RulePlanner(), SETTINGS, date(2026, 12, 14))
    return response, captured


async def test_answers_with_references_and_never_sends_sql():
    response, captured = await ask("Show my top 10 customers by revenue", set())
    assert response.outcome == "answered"
    assert "ABC Logistics" in response.answer and "₹1.85 Cr" in response.answer
    assert response.references.security == ["Customer Code in (C001, C003)"]
    assert response.references.calculations[0]["definition"] == "approved"
    # Only a structured query crosses the wire.
    assert set(captured[0]) == {"datasetKey", "dimensions", "measures", "filters", "sort", "limit"}


async def test_sales_exec_cannot_get_profit_even_by_asking():
    response, captured = await ask("Show my top 10 customers by profitability", RESTRICTED_FOR_SALES_EXEC)
    assert response.outcome == "denied"
    assert "Gross Profit" in response.answer
    assert captured == []  # nothing was executed
