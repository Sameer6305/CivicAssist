"""Thin wrapper over any OpenAI-compatible chat API (Groq, Ollama, OpenAI, ...)."""

from typing import Any, Protocol

from openai import OpenAI

from app.config import Settings


class LlmNotConfiguredError(RuntimeError):
    pass


class ChatModel(Protocol):
    model: str

    def complete(self, messages: list[dict[str, Any]], **kwargs: Any) -> Any: ...


class OpenAICompatibleChat:
    def __init__(self, settings: Settings):
        self.model = settings.llm_model
        self._client = (
            OpenAI(
                base_url=settings.llm_base_url,
                api_key=settings.llm_api_key,
                timeout=settings.llm_timeout_seconds,
                max_retries=2,
            )
            if settings.llm_configured
            else None
        )

    @property
    def configured(self) -> bool:
        return self._client is not None

    def complete(self, messages: list[dict[str, Any]], **kwargs: Any) -> Any:
        """Returns the first choice's message (has .content and, for tool calls, .tool_calls)."""
        if self._client is None:
            raise LlmNotConfiguredError("LLM_API_KEY is not set.")
        response = self._client.chat.completions.create(model=self.model, messages=messages, **kwargs)
        return response.choices[0].message
