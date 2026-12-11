"""すれちがいバトル（担当：けんじ）

  GET /battles/{user_id}/{other_id} … 2人の最新の対戦を返す。無ければ 404。

対戦は、すれちがいを新しく記録した時（routers/passing.py）に create_battle で1回だけ作る。
その時点の2人のデータを丸ごと保存するので、後で撮り直しても結果は変わらない。
"""

import logging
import random

from fastapi import APIRouter, HTTPException

from app import judge
from app.core import db, storage

router = APIRouter(tags=["battles"])

# 【変更ポイント】運の幅と、ランクの区切り（レベルがこの値以上ならそのランク）
LUCK = 5
RANKS = ((90, "S"), (70, "A"), (40, "B"), (0, "C"))


def _fighter(user: dict) -> dict:
    return {
        "user_id": user["user_id"],
        "name": user["name"],
        "move_name": user["move_name"],
        "effect": user["effect"],
        "trait": user["trait"] or "normal",
        "level": user["level"],
        "rank": next(rank for low, rank in RANKS if user["level"] >= low),
        "spirit": user["spirit"],
    }


def _story(winner: dict, loser: dict) -> str:
    def material(user: dict) -> dict:
        path = storage.file_path(user["user_id"], "text.txt")
        text = path.read_text(encoding="utf-8") if path.exists() else ""
        return {"move_name": user["move_name"], "text": text, "color": user["color"] or ""}

    try:
        story = judge.write_story(material(winner), material(loser))
    except Exception:  # キロクが作れなくても、勝敗は出す
        logging.getLogger(__name__).exception("write_story failed")
        story = "{A}の勝ち！"
    return story.replace("{A}", winner["name"]).replace("{B}", loser["name"])


def create_battle(a_id: str, b_id: str, date: str, now: float) -> None:
    """2人（どちらも叫びを登録済み）の勝敗を決めて保存する。"""
    users = [db.get_user(a_id), db.get_user(b_id)]
    a, b = (_fighter(u) for u in users)
    while True:  # 同点は運を振り直す
        for f in (a, b):
            f["luck"] = random.randint(-LUCK, LUCK)
            f["total"] = f["level"] + f["spirit"] + f["luck"]
        if a["total"] != b["total"]:
            break
    winner, loser = users if a["total"] > b["total"] else users[::-1]
    battle_id = db.add_battle(a_id, b_id, date, winner["user_id"], a, b, now)
    # shortcut: キロクは定型文なのでその場で作る。生成AIにして遅くなったら裏で作る（status は pending のまま）
    db.save_battle_story(battle_id, _story(winner, loser))


@router.get("/battles/{user_id}/{other_id}")
def get_battle(user_id: str, other_id: str):
    battle = db.get_latest_battle(user_id, other_id)
    if battle is None:
        raise HTTPException(status_code=404, detail="battle not found")
    me, opponent = battle["a_data"], battle["b_data"]
    if battle["a_id"] != user_id:
        me, opponent = opponent, me
    return {
        "status": battle["status"],
        "winner_id": battle["winner_id"],
        "story": battle["story"],
        "me": me,
        "opponent": opponent,
    }
