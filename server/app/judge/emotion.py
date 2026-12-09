"""感情モデル（担当：まっちゃん）※入っていなくても判定は動く

音声をそのままモデルに入れて「興奮度・強気さ・ポジティブさ」を 0〜1 で出す。
サーバー内だけで動く無料モデル（生成AIではない。同じ音声なら毎回同じ結果）。

モデル：audeering/wav2vec2-large-robust-12-ft-emotion-msp-dim
  - ライセンス：CC BY-NC-SA 4.0（非商用）。ストア公開しないハッカソン作品として使う。
  - 初回だけ Hugging Face から約1.2GB をダウンロードする（以降はキャッシュ）。

使うには torch と transformers が必要（server/app/judge/requirements-emotion.txt）。
入っていない・読み込めないときは None を返し、判定は音声の数値とテキストだけで行う。
環境変数 JUDGE_USE_EMOTION=0 で明示的に切ることもできる（発表当日に重いときなど）。
"""

from __future__ import annotations

import logging
import os

import numpy as np

from .features import load_audio

log = logging.getLogger(__name__)

MODEL_NAME = "audeering/wav2vec2-large-robust-12-ft-emotion-msp-dim"
MODEL_SR = 16000

_model = None  # 読み込んだモデル（1回だけ読み込む）
_processor = None
_unavailable = False  # 読み込みに失敗したら以降は試さない


def _load():
    """モデルを読み込む。使えなければ False。"""
    global _model, _processor, _unavailable
    if _model is not None:
        return True
    if _unavailable or os.environ.get("JUDGE_USE_EMOTION", "1") == "0":
        return False
    try:
        import torch
        from torch import nn
        from transformers import Wav2Vec2Processor
        from transformers.models.wav2vec2.modeling_wav2vec2 import (
            Wav2Vec2Model,
            Wav2Vec2PreTrainedModel,
        )

        # モデルカードに載っている定義をそのまま使う
        class RegressionHead(nn.Module):
            def __init__(self, config):
                super().__init__()
                self.dense = nn.Linear(config.hidden_size, config.hidden_size)
                self.dropout = nn.Dropout(config.final_dropout)
                self.out_proj = nn.Linear(config.hidden_size, config.num_labels)

            def forward(self, x):
                x = self.dropout(x)
                x = torch.tanh(self.dense(x))
                x = self.dropout(x)
                return self.out_proj(x)

        class EmotionModel(Wav2Vec2PreTrainedModel):
            def __init__(self, config):
                super().__init__(config)
                self.config = config
                self.wav2vec2 = Wav2Vec2Model(config)
                self.classifier = RegressionHead(config)
                self.post_init()

            def forward(self, input_values):
                hidden = self.wav2vec2(input_values)[0]
                return self.classifier(hidden.mean(dim=1))

        _processor = Wav2Vec2Processor.from_pretrained(MODEL_NAME)
        _model = EmotionModel.from_pretrained(MODEL_NAME).eval()
        return True
    except Exception as e:  # ライブラリが無い・DL できない・DLL が読めない など
        log.warning("感情モデルを使わずに判定します: %s", e)
        _unavailable = True
        return False


def _resample(y: np.ndarray, sr: int, target: int) -> np.ndarray:
    """簡易リサンプリング（線形補間）。叫び声の感情推定には十分。"""
    if sr == target or len(y) == 0:
        return y
    n = int(round(len(y) * target / sr))
    return np.interp(np.linspace(0, len(y) - 1, n), np.arange(len(y)), y).astype(np.float32)


def predict(audio_path: str) -> dict | None:
    """{"arousal": 興奮度, "dominance": 強気さ, "valence": ポジティブさ}（各 0〜1）。使えなければ None。"""
    if not _load():
        return None
    import torch

    y, sr = load_audio(audio_path)
    y = _resample(y, sr, MODEL_SR)
    inputs = _processor(y, sampling_rate=MODEL_SR, return_tensors="pt")
    with torch.no_grad():
        out = _model(inputs["input_values"])[0].numpy()
    arousal, dominance, valence = (float(np.clip(v, 0.0, 1.0)) for v in out)
    return {"arousal": arousal, "dominance": dominance, "valence": valence}
