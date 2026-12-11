from typing import Protocol

import numpy as np


class Embedder(Protocol):
    dim: int

    def embed(self, texts: list[str]) -> np.ndarray: ...


class SentenceTransformerEmbedder:
    """Local, free embeddings. Vectors are L2-normalised, so cosine similarity = dot product."""

    def __init__(self, model_name: str, dim: int):
        from sentence_transformers import SentenceTransformer  # heavy import: load lazily

        self._model = SentenceTransformer(model_name, device="cpu")
        actual = self._model.get_embedding_dimension()
        if actual != dim:
            raise ValueError(f"{model_name} produces {actual}-dim vectors but EMBEDDING_DIM={dim}.")
        self.dim = dim

    def embed(self, texts: list[str]) -> np.ndarray:
        return self._model.encode(
            texts, batch_size=32, normalize_embeddings=True, convert_to_numpy=True, show_progress_bar=False
        ).astype(np.float32)
