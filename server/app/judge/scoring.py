"""数値 → 色とレベル（担当：まっちゃん）

features（音声の数値・テキスト）と emotion（感情モデル）の結果を組み合わせる。
基準値は criteria.py にある。
"""

from __future__ import annotations

import colorsys

from . import criteria as C


def _norm(value: float | None, key: str, default: float = 0.0) -> float:
    """数値を criteria.RANGES の範囲で 0〜1 に直す。"""
    if value is None:
        return default
    lo, hi = C.RANGES[key]
    return min(max((value - lo) / (hi - lo), 0.0), 1.0)


def scores(feat: dict, text: dict, emo: dict | None) -> dict:
    """判定に使う 0〜1 の点数。感情モデルが無ければ arousal / valence は None。"""
    return {
        "loudness": _norm(feat["loudness_db"], "loudness_db"),
        "duration": _norm(feat["duration_sec"], "duration_sec"),
        "pitch_height": _norm(feat["pitch_st"], "pitch_st"),
        "pitch_range": _norm(feat["pitch_range_st"], "pitch_range_st"),
        "brightness": _norm(feat["centroid_hz"], "centroid_hz", default=0.5),
        "roughness": _norm(feat["flatness"], "flatness"),
        "text": _norm(text["text_score"], "text_score"),
        "arousal": emo["arousal"] if emo else None,
        "valence": emo["valence"] if emo else None,
    }


def level(s: dict) -> tuple[int, float]:
    """(レベル, 合計点 0〜1)。"""
    weights = {k: w for k, w in C.LEVEL_WEIGHTS.items() if s.get(k) is not None}
    total_w = sum(weights.values())
    total = sum(w * s[k] for k, w in weights.items()) / total_w if total_w else 0.0
    steps = C.LEVEL_MAX - C.LEVEL_MIN + 1
    lv = C.LEVEL_MIN + min(int(total * steps), steps - 1)
    return lv, total


def color(s: dict) -> str:
    """#RRGGBB。"""
    # 声のトーン（低い・暗い 0 〜 高い・明るい 1）
    tone = (s["pitch_height"] + s["brightness"]) / 2
    hue = C.HUE_DARK + (C.HUE_BRIGHT - C.HUE_DARK) * tone
    if s["valence"] is not None:
        hue += (s["valence"] - 0.5) * 2 * C.HUE_VALENCE_SHIFT
    hue %= 360.0

    vivid = s["arousal"] if s["arousal"] is not None else max(s["roughness"], s["loudness"])
    sat = C.SATURATION_RANGE[0] + (C.SATURATION_RANGE[1] - C.SATURATION_RANGE[0]) * vivid
    val = C.VALUE_RANGE[0] + (C.VALUE_RANGE[1] - C.VALUE_RANGE[0]) * s["loudness"]

    r, g, b = colorsys.hsv_to_rgb(hue / 360.0, sat, val)
    return "#{:02X}{:02X}{:02X}".format(round(r * 255), round(g * 255), round(b * 255))
