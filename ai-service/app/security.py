import secrets
from typing import Annotated

from fastapi import Depends, Header, HTTPException, status

from app.config import Settings, get_settings


def require_service_key(
    settings: Annotated[Settings, Depends(get_settings)],
    x_service_key: Annotated[str | None, Header()] = None,
) -> None:
    """Only the .NET API (which knows AI_SERVICE_KEY) may call this service."""
    expected = settings.ai_service_key
    if not expected:
        return  # key not configured: open (local experiments only)
    if not x_service_key or not secrets.compare_digest(x_service_key, expected):
        raise HTTPException(status.HTTP_401_UNAUTHORIZED, "Missing or invalid X-Service-Key header.")
