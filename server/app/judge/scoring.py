"""数値 → レベル（担当：まっちゃん）

features（音声の数値・テキスト）・motion（動き）・emotion（感情モデル）の結果を組み合わせる。
基準値は criteria.py にある。
"""

from __future__ import annotations

from . import criteria as C


def _norm(value: float | None, key: str, default: float = 0.0) -> float:
    """数値を criteria.RANGES の範囲で 0〜1 に直す。"""
    if value is None:
        return default
    lo, hi = C.RANGES[key]
    return min(max((value - lo) / (hi - lo), 0.0), 1.0)


def scores(feat: dict, text: dict, emo: dict | None, mot: dict | None = None) -> dict:
    """判定に使う 0〜1 の点数。感情モデルや動きが無ければ、その点数は None。"""
    motion = None
    if mot is not None:
        motion = sum(w * _norm(mot[k], k) for k, w in C.MOTION_WEIGHTS.items()) / sum(C.MOTION_WEIGHTS.values())
    return {
        "loudness": _norm(feat["loudness_db"], "loudness_db"),
        "duration": _norm(feat["duration_sec"], "duration_sec"),
        "pitch_height": _norm(feat["pitch_st"], "pitch_st"),
        "pitch_range": _norm(feat["pitch_range_st"], "pitch_range_st"),
        "brightness": _norm(feat["centroid_hz"], "centroid_hz", default=0.5),
        "roughness": _norm(feat["flatness"], "flatness"),
        "clarity": _norm(feat["clarity"], "clarity"),
        "voice": _norm(feat["voiced_ratio"], "voiced_ratio"),  # 声らしさ。雑音だけなら 0
        "text": _norm(text["text_score"], "text_score"),
        "motion": motion,
        "arousal": emo["arousal"] if emo else None,
        "valence": emo["valence"] if emo else None,
    }


def level(s: dict) -> tuple[int, float]:
    """(レベル, 合計点 0〜1)。"""
    weights = {k: w for k, w in C.LEVEL_WEIGHTS.items() if s.get(k) is not None}
    total_w = sum(weights.values())
    total = sum(w * s[k] for k, w in weights.items()) / total_w if total_w else 0.0
    if s.get("motion") is not None:
        total = (1 - C.LEVEL_MOTION_SHARE) * total + C.LEVEL_MOTION_SHARE * s["motion"]
    total *= s["voice"]  # 声が入っていなければ、音が大きくても動きが激しくても点を付けない
    lv = C.LEVEL_MIN + round(total * (C.LEVEL_MAX - C.LEVEL_MIN))
    return lv, total
