"""数値 → レベル（担当：まっちゃん）

features（音声の数値・テキスト）・motion（動き）の結果を組み合わせる。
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


def scores(feat: dict, text: dict, mot: dict | None = None) -> dict:
    """判定に使う 0〜1 の点数。動きが測れなければ motion は None。"""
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
    }


def level(s: dict) -> tuple[int, float]:
    """(レベル, 合計点 0〜1)。"""
    total = sum(w * s[k] for k, w in C.LEVEL_WEIGHTS.items()) / sum(C.LEVEL_WEIGHTS.values())
    lo, hi = C.LEVEL_VOICE_RANGE
    total = min(max((total - lo) / (hi - lo), 0.0), 1.0)
    if s.get("motion") is not None:
        total = (1 - C.LEVEL_MOTION_SHARE) * total + C.LEVEL_MOTION_SHARE * s["motion"]
    total *= s["voice"]  # 声が入っていなければ、音が大きくても動きが激しくても点を付けない
    lv = C.LEVEL_MIN + round(total * (C.LEVEL_MAX - C.LEVEL_MIN))
    return lv, total
