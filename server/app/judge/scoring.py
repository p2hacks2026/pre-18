"""数値 → 色とレベル（担当：まっちゃん）

features（音声の数値・テキスト）と emotion（感情モデル）の結果を組み合わせる。
基準値は criteria.py にある。
"""

from __future__ import annotations

import colorsys

import numpy as np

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
        "clarity": _norm(feat["clarity"], "clarity"),
        "pitch_st": feat["pitch_st"],  # 色相はこの値（半音）から直接決める
        "text": _norm(text["text_score"], "text_score"),
        "arousal": emo["arousal"] if emo else None,
        "valence": emo["valence"] if emo else None,
    }


def level(s: dict) -> tuple[int, float]:
    """(レベル, 合計点 0〜1)。"""
    weights = {k: w for k, w in C.LEVEL_WEIGHTS.items() if s.get(k) is not None}
    total_w = sum(weights.values())
    total = sum(w * s[k] for k, w in weights.items()) / total_w if total_w else 0.0
    lv = C.LEVEL_MIN + round(total * (C.LEVEL_MAX - C.LEVEL_MIN))
    return lv, total


def _hue(pitch_st: float | None) -> float:
    """声の高さ（普段の声から何半音高いか）→ 色相（0〜360度）。"""
    if pitch_st is None:
        return C.HUE_NO_PITCH
    xs = [p[0] for p in C.HUE_BY_PITCH_ST]
    ys = [p[1] for p in C.HUE_BY_PITCH_ST]
    return float(np.interp(pitch_st, xs, ys)) % 360.0


def color(s: dict) -> str:
    """#RRGGBB。高さ → 色相、声質（澄み具合）→ 彩度、声量 → 明度。"""
    hue = _hue(s["pitch_st"])
    sat = C.SATURATION_RANGE[0] + (C.SATURATION_RANGE[1] - C.SATURATION_RANGE[0]) * s["clarity"]
    val = C.VALUE_RANGE[0] + (C.VALUE_RANGE[1] - C.VALUE_RANGE[0]) * s["loudness"]

    r, g, b = colorsys.hsv_to_rgb(hue / 360.0, sat, val)
    return "#{:02X}{:02X}{:02X}".format(round(r * 255), round(g * 255), round(b * 255))
