"""Gemini API（担当：まっちゃん）※使えなくても判定は動く

環境変数 GEMINI_API_KEY がある時だけ使う。キーが無い・つながらない・回数の上限・
おかしな答え のときは None を返し、呼ぶ側が定型文に切り替える。
Google に送るのは、叫んだ言葉と声の特徴だけ。名前・性別・位置・音声・動画は送らない。

API の説明：https://ai.google.dev/gemini-api/docs/interactions
"""

from __future__ import annotations

import json
import logging
import os
import urllib.error
import urllib.request

log = logging.getLogger(__name__)

URL = "https://generativelanguage.googleapis.com/v1beta/interactions"
API_REVISION = "2026-05-20"
# 【変更ポイント】使うモデル（無料枠があり、速いもの）
MODEL = os.environ.get("GEMINI_MODEL", "gemini-3.5-flash-lite")
TIMEOUT_SEC = 8.0  # これだけ待って返事が無ければ定型文にする


def ask_json(instruction: str, data: dict, schema: dict) -> dict | None:
    """instruction（指示）と data（材料）を送り、schema の形の答えをもらう。失敗したら None。"""
    key = os.environ.get("GEMINI_API_KEY", "").strip()
    if not key:
        return None
    body = {
        "model": MODEL,
        "system_instruction": instruction,
        "input": json.dumps(data, ensure_ascii=False),
        "response_format": {"type": "text", "mime_type": "application/json", "schema": schema},
        "generation_config": {"thinking_level": "minimal"},
        "store": False,  # やりとりを Google 側の履歴に残さない
    }
    try:
        req = urllib.request.Request(
            URL,
            data=json.dumps(body).encode(),
            headers={"Content-Type": "application/json", "x-goog-api-key": key, "Api-Revision": API_REVISION},
        )
        with urllib.request.urlopen(req, timeout=TIMEOUT_SEC) as res:
            r = json.load(res)
        if r["status"] != "completed":
            raise ValueError(f"status={r['status']}")
        text = "".join(
            c["text"]
            for step in r["steps"] if step.get("type") == "model_output"
            for c in step["content"] if c.get("type") == "text"
        )
        answer = json.loads(text)
        if not isinstance(answer, dict):
            raise ValueError("答えの形がおかしい")
        return answer
    except urllib.error.HTTPError as e:  # 429 は回数の上限、401・403 はキーの間違い
        log.warning("Gemini を使わずに続けます: HTTP %s", e.code)
    except Exception as e:  # キーや叫んだ言葉をログに出さないよう、種類だけ書く
        log.warning("Gemini を使わずに続けます: %s", type(e).__name__)
    return None
