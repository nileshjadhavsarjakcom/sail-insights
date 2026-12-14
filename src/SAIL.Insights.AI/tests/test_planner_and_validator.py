from datetime import date

from app.models import QueryFilter, QueryPlan
from app.planner import PlanningContext, RulePlanner
from app.planner.rule_planner import restricted_mention
from app.validator import validate_plan

TODAY = date(2026, 12, 14)


async def plan(question, catalogue):
    return await RulePlanner().plan(PlanningContext(question, catalogue, TODAY, 500))


async def test_kpi_for_this_month(management_catalogue):
    p = await plan("What is my booking volume this month?", management_catalogue)
    assert p.measures == ["bookingCount"]
    assert p.dimensions == []
    assert p.visual == "kpi"
    assert p.filters == [QueryFilter(field="bookingMonth", operator="eq", values=["2026-12"])]
    assert validate_plan(p, management_catalogue, 500).ok


async def test_top_customers_by_profitability(management_catalogue):
    p = await plan("Show my top 10 customers by profitability", management_catalogue)
    assert p.measures == ["grossProfit"]
    assert p.dimensions == ["customerName"]
    assert p.limit == 10
    assert p.sort[0].key == "grossProfit" and p.sort[0].direction == "desc"
    assert p.visual == "bar"


async def test_profit_margin_is_not_also_matched_as_profit(management_catalogue):
    p = await plan("profit margin by carrier for exports this year", management_catalogue)
    assert p.measures == ["profitMargin"]
    assert p.dimensions == ["carrier"]
    assert QueryFilter(field="tradeDirection", operator="in", values=["Export"]) in p.filters
    assert QueryFilter(field="financialYear", operator="eq", values=["FY2026-27"]) in p.filters


async def test_monthly_trend_uses_line(management_catalogue):
    p = await plan("monthly revenue trend for India", management_catalogue)
    assert p.dimensions[0] == "bookingMonth"
    assert p.visual == "line"
    assert QueryFilter(field="country", operator="in", values=["India"]) in p.filters


def test_restricted_measures_are_detected_for_sales_exec(sales_exec_catalogue, management_catalogue):
    assert restricted_mention("Show my top 10 customers by profitability", sales_exec_catalogue) == "Gross Profit"
    assert restricted_mention("What is the gross profit this month?", sales_exec_catalogue) == "Gross Profit"
    assert restricted_mention("total cost by carrier", sales_exec_catalogue) == "Total Cost"
    assert restricted_mention("Show my top 10 customers by profitability", management_catalogue) is None


async def test_unknown_measure_asks_for_clarification(management_catalogue):
    p = await plan("how are things going?", management_catalogue)
    assert p.intent == "clarify"
    assert not validate_plan(p, management_catalogue, 500).ok


def test_validator_rejects_keys_outside_the_user_catalogue(sales_exec_catalogue):
    # e.g. an LLM hallucinating or being prompt-injected into asking for a restricted measure
    p = QueryPlan(datasetKey="booking-performance", dimensions=["customerName"], measures=["grossProfit"])
    result = validate_plan(p, sales_exec_catalogue, 500)
    assert not result.ok
    assert "'grossProfit' is not an available measure." in result.errors


def test_validator_rejects_sql_looking_keys_and_other_datasets(management_catalogue):
    p = QueryPlan(datasetKey="booking-performance", dimensions=["1;DROP TABLE x"], measures=["totalTeus"])
    assert not validate_plan(p, management_catalogue, 500).ok
    p = QueryPlan(datasetKey="finance-ledger", measures=["totalTeus"])
    assert not validate_plan(p, management_catalogue, 500).ok
    p = QueryPlan(datasetKey="booking-performance", measures=["totalTeus"], limit=100000)
    assert not validate_plan(p, management_catalogue, 500).ok
