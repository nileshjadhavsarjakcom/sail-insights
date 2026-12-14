import logging

from fastapi import Depends, FastAPI, Header, HTTPException

from .agent import answer, create_planner
from .config import Settings, get_settings
from .models import AskRequest, AskResponse
from .sail_api import SailApiClient

logging.basicConfig(level=logging.INFO)

app = FastAPI(
    title="SAIL Insights - Jennifer AI Service",
    version="0.1.0",
    description="Conversational analytics. Reads data only through the SAIL Insights API, as the user.",
)


def identity_headers(
    settings: Settings = Depends(get_settings),
    authorization: str | None = Header(default=None),
    x_dev_user: str | None = Header(default=None),
) -> dict[str, str]:
    if authorization:
        return {"Authorization": authorization}
    if settings.allow_dev_identity and x_dev_user:
        return {"X-Dev-User": x_dev_user}
    raise HTTPException(status_code=401, detail="User identity is required.")


@app.get("/health")
async def health(settings: Settings = Depends(get_settings)) -> dict[str, str]:
    return {"status": "ok", "planner": "azure-openai" if settings.llm_enabled else "rules"}


@app.post("/v1/ask", response_model=AskResponse, response_model_by_alias=True)
async def ask(
    request: AskRequest,
    headers: dict[str, str] = Depends(identity_headers),
    settings: Settings = Depends(get_settings),
) -> AskResponse:
    async with SailApiClient(settings, headers) as api:
        return await answer(request, api, create_planner(settings), settings)
