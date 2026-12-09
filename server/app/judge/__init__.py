"""声の判定（担当：まっちゃん）

らいとの routers/media.py から呼ぶ：
    from app import judge
    result = judge.evaluate(audio_path, text, gender)   # {"color": "#RRGGBB", "level": int}

判定の流れ：
  1. features.extract      音声の数値（音量・長さ・声の高さと抑揚・明るさ・荒さ）
  2. features.text_features 本人が入力したテキスト（「！」の数など）
  3. emotion.predict        感情モデル（興奮度・ポジティブさ）。使えなければ省略
  4. scoring                1〜3 を組み合わせて色とレベルにする（基準は criteria.py）
"""

from __future__ import annotations

from . import emotion, features, scoring

GENDERS = ("male", "female", "other")


def analyze(audio_path: str, text: str, gender: str) -> dict:
    """判定の途中経過もすべて返す（基準の調整・デバッグ用）。"""
    if gender not in GENDERS:
        gender = "other"
    feat = features.extract(audio_path, gender)
    txt = features.text_features(text)
    emo = emotion.predict(audio_path)
    s = scoring.scores(feat, txt, emo)
    lv, total = scoring.level(s)
    return {
        "color": scoring.color(s),
        "level": lv,
        "total_score": total,
        "scores": s,
        "features": feat,
        "text": txt,
        "emotion": emo,
    }


def evaluate(audio_path: str, text: str, gender: str) -> dict:
    """叫び声から色とレベルを決める。

    audio_path: wav ファイルのパス
    text:       本人が入力した叫びの言葉
    gender:     "male" / "female" / "other"（それ以外は "other" 扱い）
    返り値:      {"color": "#RRGGBB", "level": int}
    音声ファイルが読めないときは例外（soundfile.LibsndfileError など）を投げる。
    """
    r = analyze(audio_path, text, gender)
    return {"color": r["color"], "level": r["level"]}
