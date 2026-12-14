"""Client for the SAIL Insights .NET API, acting on behalf of the signed-in user."""

from typing import Any

import httpx

from .config import Settings
from .models import Catalogue


class SailApiError(Exception):
    def __init__(self, status_code: int, message: str, restricted_keys: list[str] | None = None):
        super().__init__(message)
        self.status_code = status_code
        self.message = message
        self.restricted_keys = restricted_keys or []


class SailApiClient:
    """
    Every call carries the user's own identity (Entra ID bearer token, or the dev persona header).
    The API applies application, dataset, row, column and measure security exactly as it does for
    reports, so Jennifer can never return data the user could not see in a report.
    """

    def __init__(self, settings: Settings, identity_headers: dict[str, str], transport: httpx.AsyncBaseTransport | None = None):
        headers = {**identity_headers, "X-SAIL-Origin": "ai"}
        self._client = httpx.AsyncClient(
            base_url=settings.sail_api_base_url,
            headers=headers,
            timeout=settings.sail_api_timeout_seconds,
            transport=transport,
        )

    async def __aenter__(self) -> "SailApiClient":
        return self

    async def __aexit__(self, *exc: object) -> None:
        await self._client.aclose()

    async def list_datasets(self, application_key: str) -> list[dict[str, Any]]:
        return await self._get(f"/api/applications/{application_key}/datasets")

    async def get_catalogue(self, dataset_key: str) -> Catalogue:
        return Catalogue.model_validate(await self._get(f"/api/datasets/{dataset_key}"))

    async def run_query(self, query: dict[str, Any]) -> dict[str, Any]:
        response = await self._client.post("/api/query", json=query)
        return self._handle(response)

    async def _get(self, path: str) -> Any:
        return self._handle(await self._client.get(path))

    @staticmethod
    def _handle(response: httpx.Response) -> Any:
        if response.is_success:
            return response.json()
        try:
            body = response.json()
        except ValueError:
            body = {}
        raise SailApiError(response.status_code, body.get("title") or response.reason_phrase, body.get("restrictedKeys"))
