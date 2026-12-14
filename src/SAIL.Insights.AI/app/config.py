from functools import lru_cache

from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_file=".env", extra="ignore")

    # Jennifer has no database credentials. All data is read through the .NET API as the user.
    sail_api_base_url: str = "http://localhost:5080"
    sail_api_timeout_seconds: float = 30.0

    azure_openai_endpoint: str = ""
    azure_openai_api_key: str = ""
    azure_openai_deployment: str = ""
    azure_openai_api_version: str = "2024-10-21"

    # Only for local development: forward the X-Dev-User persona header to the API.
    allow_dev_identity: bool = False

    max_rows: int = 500

    @property
    def llm_enabled(self) -> bool:
        return bool(self.azure_openai_endpoint and self.azure_openai_deployment)


@lru_cache
def get_settings() -> Settings:
    return Settings()
