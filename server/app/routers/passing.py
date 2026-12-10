"""すれちがい API（担当：けんじ）

  POST /location            … 位置を送る。新しくすれちがった相手の user_id 一覧を返す。
  GET  /passings/{user_id}  … すれちがった相手の一覧（回数・最後の日付つき）。
  POST /debug/pass          … デモ用：すれちがった扱いにする。
  POST /debug/reset-today   … デモ用：今日の記録を消して、1日1回の制限を解除する。

すれちがいの仕組み：
  1. スマホがアプリを開いている間、数十秒ごとに POST /location で位置を送る。
  2. サーバーは「最近（config.LOCATION_TTL_SEC 秒以内）位置を送ってきた他の人」のうち、
     config.PASSING_RADIUS_M メートル以内にいる人を探す。
  3. 見つかった人とのすれちがいを記録する。同じ相手とは日本時間で1日1回まで。
  4. 記録した相手は、両方のスマホの次の POST /location の返り値に1回だけ入る。

送る・返す形は CLAUDE.md の「受け渡し形式」に合わせている。
一覧は Unity の JsonUtility で読めるように {"user_ids": [...]} のように包んで返す。
"""

import math
import random
import time
from datetime import datetime, timedelta, timezone

from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field

from app.core import config, db
from app.routers import battles

router = APIRouter(tags=["passing"])


# ---------------------------------------------------------------------------
# 計算の部品
# ---------------------------------------------------------------------------
def distance_m(lat1: float, lng1: float, lat2: float, lng2: float) -> float:
    """2点間の距離（メートル）。地球を球として計算する（ハバーサイン公式）。"""
    r = 6_371_000  # 地球の半径（m）
    p1, p2 = math.radians(lat1), math.radians(lat2)
    dp = p2 - p1
    dl = math.radians(lng2 - lng1)
    a = math.sin(dp / 2) ** 2 + math.cos(p1) * math.cos(p2) * math.sin(dl / 2) ** 2
    return 2 * r * math.asin(math.sqrt(a))


def today(now: float) -> str:
    """now（Unix 秒）の日付を "2026-12-09" の形で返す。日付の区切りは config の時差で決まる。"""
    tz = timezone(timedelta(hours=config.TIMEZONE_OFFSET_HOURS))
    return datetime.fromtimestamp(now, tz).date().isoformat()


def require_user(user_id: str) -> None:
    """ユーザーがいなければ 404 を返して処理を止める。"""
    if db.get_user(user_id) is None:
        raise HTTPException(status_code=404, detail=f"user not found: {user_id}")


def registered(user_id: str) -> bool:
    """叫びを登録した人（判定済み）だけがすれちがいの対象。"""
    user = db.get_user(user_id)
    return user is not None and user["level"] is not None


def record_passing(user_id: str, other_id: str, now: float) -> bool:
    """すれちがいを記録し、今日はじめてなら対戦を作る。新しく記録したら True。"""
    date = today(now)
    created = db.add_passing(user_id, other_id, date, now)
    if created:
        battles.create_battle(user_id, other_id, date, now)
    return created


# ---------------------------------------------------------------------------
# POST /location
# ---------------------------------------------------------------------------
class LocationRequest(BaseModel):
    user_id: str
    lat: float = Field(ge=-90, le=90)     # 緯度
    lng: float = Field(ge=-180, le=180)   # 経度
    # スマホが位置を測った時刻（Unix 秒）。Unity の LocationInfo.timestamp をそのまま送る。
    # 照合にはサーバーが受け取った時刻を使う（スマホの時計がずれていても困らないように）。
    timestamp: float


class LocationResponse(BaseModel):
    user_ids: list[str]  # 新しくすれちがった相手。いなければ空の一覧 []


@router.post("/location", response_model=LocationResponse)
def post_location(body: LocationRequest):
    require_user(body.user_id)
    now = time.time()

    # 1. 自分の位置を保存する
    db.save_location(body.user_id, body.lat, body.lng, body.timestamp, now)

    # 2. 近くにいる人を探して、すれちがいを記録する（その日すでにあれば何もしない）
    others = db.get_recent_locations(
        since=now - config.LOCATION_TTL_SEC, exclude_user_id=body.user_id
    ) if registered(body.user_id) else []
    for other in others:
        # 【変更ポイント】すれちがいの条件。距離以外の条件を足すならここ
        if (distance_m(body.lat, body.lng, other["lat"], other["lng"]) <= config.PASSING_RADIUS_M
                and registered(other["user_id"])):
            record_passing(body.user_id, other["user_id"], now)

    # 3. まだ知らせていない相手を返す（相手側が先に記録した分も含む）
    return {"user_ids": db.pop_new_passings(body.user_id)}


# ---------------------------------------------------------------------------
# GET /passings/{user_id}
# ---------------------------------------------------------------------------
class PassingItem(BaseModel):
    user_id: str
    name: str
    count: int      # その相手とすれちがった回数（日数）
    last_date: str  # 最後にすれちがった日 "2026-12-09"


class PassingsResponse(BaseModel):
    passings: list[PassingItem]  # 最近すれちがった順


@router.get("/passings/{user_id}", response_model=PassingsResponse)
def get_passings(user_id: str):
    require_user(user_id)
    return {"passings": db.list_passings(user_id)}


# ---------------------------------------------------------------------------
# デモ用デバッグAPI（ボタンはけんじが UI/ に作る）
# config.DEBUG_API_ENABLED が False のときは 404 を返す。
# ---------------------------------------------------------------------------
def require_debug() -> None:
    if not config.DEBUG_API_ENABLED:
        raise HTTPException(status_code=404, detail="debug api disabled")


class DebugPassRequest(BaseModel):
    user_id: str
    # すれちがう相手。省略すると自分以外からランダムに1人選ぶ
    other_id: str | None = None


class DebugPassResponse(BaseModel):
    other_id: str
    # True：新しく記録した。False：今日すでにすれちがっていた（記録は増えない）
    created: bool


@router.post("/debug/pass", response_model=DebugPassResponse)
def debug_pass(body: DebugPassRequest):
    """位置に関係なく、すれちがった扱いにする。

    記録した相手は、次の POST /location の返り値に入る（普通のすれちがいと同じ）。
    1日1回の制限はかかるので、同じ相手ともう一度やるなら先に /debug/reset-today を呼ぶ。
    """
    require_debug()
    require_user(body.user_id)

    if not registered(body.user_id):
        raise HTTPException(status_code=400, detail="shout not registered")

    other_id = body.other_id
    if other_id is None:
        candidates = [u for u in db.list_other_user_ids(body.user_id) if registered(u)]
        if not candidates:
            raise HTTPException(status_code=404, detail="no other users")
        other_id = random.choice(candidates)
    elif other_id == body.user_id:
        raise HTTPException(status_code=400, detail="cannot pass yourself")
    else:
        require_user(other_id)
        if not registered(other_id):
            raise HTTPException(status_code=400, detail="other has no shout")

    created = record_passing(body.user_id, other_id, time.time())
    return {"other_id": other_id, "created": created}


class DebugResetRequest(BaseModel):
    # この人が関わる今日の記録だけ消す。省略すると全員分の今日の記録を消す
    user_id: str | None = None


class DebugResetResponse(BaseModel):
    deleted: int  # 消した行数（1回のすれちがいで2行）


@router.post("/debug/reset-today", response_model=DebugResetResponse)
def debug_reset_today(body: DebugResetRequest):
    """今日のすれちがい記録を消して、同じ相手と今日もう一度すれちがえるようにする。

    今日の分の回数は一度減るが、もう一度すれちがえば元に戻る。
    """
    require_debug()
    deleted = db.delete_passings_on(today(time.time()), body.user_id)
    return {"deleted": deleted}
