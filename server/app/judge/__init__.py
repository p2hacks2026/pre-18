"""声の判定（担当：まっちゃん）

らいとの routers/media.py から呼ぶ：
    from app import judge
    r = judge.evaluate(audio_path, text, gender, motion_path)
    # {"level": int, "move_name": str, "spirit": int, "effect": str}
けんじの routers/battles.py から呼ぶ：
    story = judge.write_story(winner, loser)   # {A}＝勝った人、{B}＝負けた人

判定の流れ：
  1. features.extract      音声の数値（音量・長さ・声の高さと抑揚・明るさ・荒さ）
  2. features.text_features 本人が入力したテキスト（「！」の数など）
  3. motion.extract         動きの激しさ・大きさ（レベルに使う）。測れなければ省略
  4. emotion.predict        感情モデル（興奮度。レベルに使う）。使えなければ省略
  5. scoring                1〜4 を組み合わせてレベルにする（基準は criteria.py）
"""

from __future__ import annotations

from . import emotion, features, motion, scoring, words

GENDERS = ("male", "female", "other")


def analyze(audio_path: str, text: str, gender: str, motion_path: str | None = None) -> dict:
    """判定の途中経過もすべて返す（基準の調整・デバッグ用）。Gemini は使わない。"""
    if gender not in GENDERS:
        gender = "other"
    feat = features.extract(audio_path, gender)
    txt = features.text_features(text)
    emo = emotion.predict(audio_path)
    mot = motion.extract(motion_path)
    s = scoring.scores(feat, txt, emo, mot)
    lv, total = scoring.level(s)
    effect = words.effect(feat)
    trait = words.trait(feat, s)
    return {
        "level": lv,
        "move_name": words.move_name(text, effect, trait, feat),
        "spirit": words.spirit(s),
        "effect": effect,
        "trait": trait,
        "total_score": total,
        "scores": s,
        "features": feat,
        "text": txt,
        "motion": mot,
        "emotion": emo,
    }


def evaluate(audio_path: str, text: str, gender: str, motion_path: str | None = None) -> dict:
    """叫び声と動きからレベル・技名・気合度・エフェクトの種類を決める。

    audio_path:  wav ファイルのパス
    text:        本人が入力した叫びの言葉
    gender:      "male" / "female" / "other"（それ以外は "other" 扱い）
    motion_path: motion.json のパス（姿勢推定に失敗した時は None → 声だけで判定）
    返り値:       {"level": 1〜100, "move_name": str, "spirit": 0〜20, "effect": "bullet"|"beam"|"wave"}
    音声ファイルが読めないときは例外（soundfile.LibsndfileError など）を投げる。
    """
    r = analyze(audio_path, text, gender, motion_path)
    # 技名と気合度は Gemini に決めてもらう。使えなければ定型文のまま
    r.update(words.ai_move(text, r["effect"], r["trait"], r["scores"]) or {})
    return {k: r[k] for k in ("level", "move_name", "spirit", "effect")}


def write_story(winner: dict, loser: dict) -> str:
    """戦いのキロク（勝敗の理由）を書く。

    winner / loser: {"move_name": str, "text": str, "color": "#RRGGBB"}
    返り値の {A} は勝った人、{B} は負けた人。名前への差し替えは呼ぶ側で行う：
        story.replace("{A}", 勝った人の名前).replace("{B}", 負けた人の名前)
    """
    return words.write_story(winner, loser)
