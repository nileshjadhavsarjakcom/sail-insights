import pytest

from app.models import Catalogue

FIELDS = [
    {"key": "bookingMonth", "label": "Booking Month", "dataType": "string", "synonyms": ["month", "monthly", "trend"]},
    {"key": "financialYear", "label": "Financial Year", "dataType": "string", "synonyms": ["fy", "year"]},
    {"key": "customerName", "label": "Customer Name", "dataType": "string", "synonyms": ["customer", "customers", "client"]},
    {"key": "businessLocation", "label": "Business Location", "dataType": "string", "synonyms": ["branch", "location"]},
    {"key": "country", "label": "Country", "dataType": "string", "synonyms": ["nation"]},
    {"key": "containerSize", "label": "Container Size", "dataType": "string", "synonyms": ["size"]},
    {"key": "carrier", "label": "Carrier", "dataType": "string", "synonyms": ["carriers", "line"]},
    {"key": "tradeDirection", "label": "Trade Direction", "dataType": "string", "synonyms": ["direction"]},
]

ALL_MEASURES = [
    {"key": "bookingCount", "label": "Booking Count", "format": "number", "synonyms": ["bookings", "booking volume", "volume"]},
    {"key": "totalTeus", "label": "Total TEUs", "format": "number", "synonyms": ["teu", "teus"]},
    {"key": "freightRevenue", "label": "Freight Revenue", "format": "currency", "synonyms": ["revenue", "sales"]},
    {"key": "totalCost", "label": "Total Cost", "format": "currency", "synonyms": ["cost", "costs"]},
    {"key": "grossProfit", "label": "Gross Profit", "format": "currency", "synonyms": ["profit", "gp", "profitability"]},
    {"key": "profitMargin", "label": "Profit Margin %", "format": "percent", "synonyms": ["margin", "profit margin"]},
]

RESTRICTED_FOR_SALES_EXEC = {"totalCost", "grossProfit", "profitMargin"}


def _catalogue(restricted: set[str]) -> Catalogue:
    return Catalogue.model_validate(
        {
            "datasetKey": "booking-performance",
            "name": "Booking Performance",
            "fields": FIELDS,
            "measures": [m for m in ALL_MEASURES if m["key"] not in restricted],
            "restricted": [m["label"] for m in ALL_MEASURES if m["key"] in restricted],
        }
    )


@pytest.fixture
def management_catalogue() -> Catalogue:
    return _catalogue(set())


@pytest.fixture
def sales_exec_catalogue() -> Catalogue:
    return _catalogue(RESTRICTED_FOR_SALES_EXEC)
