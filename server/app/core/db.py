"""データベース（担当：イハ）

SQLite（Python に最初から入っている、ファイル1つで動く DB）を使う。
DB の読み書きはすべてこのファイルの関数を通す。他の人は SQL を直接書かない。

構成：
  1. 接続     … connect()
  2. テーブル … init_db()   ← テーブルを足すときはここ
  3. ユーザー … create_user() / get_user() / save_judge_result()
  4. 位置     … save_location() / get_recent_locations()
  5. すれちがい … add_passing() / pop_new_passings() / list_passings()
                 / delete_passings_on() / list_other_user_ids()
"""

import json
import sqlite3
import uuid
from datetime import datetime, timezone

from app.core import config


# ---------------------------------------------------------------------------
# 1. 接続
# ---------------------------------------------------------------------------
def connect() -> sqlite3.Connection:
    """DB に接続する。使い終わったら閉じる（with 文で使う）。

    使い方：
        with connect() as conn:
            conn.execute("SELECT ...")

    with を抜けると自動で保存（commit）される。エラー時は取り消される。
    """
    config.DB_PATH.parent.mkdir(parents=True, exist_ok=True)
    conn = sqlite3.connect(config.DB_PATH)
    # 結果を row["name"] のように列名で取り出せるようにする
    conn.row_factory = sqlite3.Row
    return conn


# ---------------------------------------------------------------------------
# 2. テーブル
# ---------------------------------------------------------------------------
def init_db() -> None:
    """テーブルが無ければ作る。サーバー起動時に main.py から1回呼ばれる。

    【変更ポイント】テーブルや列を足すときはここに書く。
    すでに DB ファイルがある場合、CREATE TABLE IF NOT EXISTS は既存の表を変えない。
    列を足したら server/data/app.db を消して作り直す（開発中はそれで十分）。
    """
    with connect() as conn:
        conn.executescript(
            """
            CREATE TABLE IF NOT EXISTS users (
                user_id    TEXT PRIMARY KEY,   -- ランダムな文字列（uuid）
                name       TEXT NOT NULL,
                gender     TEXT NOT NULL,      -- male / female / other
                avatar     TEXT NOT NULL,      -- 見た目の設定（JSON を文字列で保存）
                color      TEXT,               -- 判定結果 "#RRGGBB"（判定前は NULL）
                level      INTEGER,            -- 判定結果（判定前は NULL）
                created_at TEXT NOT NULL       -- 登録日時（UTC、ISO 形式）
            );

            -- 各ユーザーの「最後に送られてきた位置」だけを持つ（1人1行、送るたびに上書き）
            CREATE TABLE IF NOT EXISTS locations (
                user_id     TEXT PRIMARY KEY,
                lat         REAL NOT NULL,     -- 緯度
                lng         REAL NOT NULL,     -- 経度
                measured_at REAL NOT NULL,     -- スマホが位置を測った時刻（Unix 秒、参考用）
                received_at REAL NOT NULL      -- サーバーが受け取った時刻（Unix 秒、照合に使う）
            );

            -- すれちがいの記録。A と B がすれちがうと (A→B) と (B→A) の2行ができる。
            -- UNIQUE(user_id, other_id, date) で「同じ相手とは1日1回」を DB が保証する。
            CREATE TABLE IF NOT EXISTS passings (
                user_id    TEXT NOT NULL,      -- 自分
                other_id   TEXT NOT NULL,      -- すれちがった相手
                date       TEXT NOT NULL,      -- すれちがった日（"2026-12-09"、日本時間）
                notified   INTEGER NOT NULL DEFAULT 0,  -- 自分のスマホに知らせたら 1
                created_at REAL NOT NULL,      -- 記録した時刻（Unix 秒）
                UNIQUE (user_id, other_id, date)
            );

            -- 【変更ポイント】新しいテーブルはここに足す
            """
        )
    conn.close()


# ---------------------------------------------------------------------------
# 3. ユーザー
# ---------------------------------------------------------------------------
def create_user(name: str, gender: str, avatar: dict) -> str:
    """ユーザーを登録して、新しい user_id を返す。"""
    user_id = uuid.uuid4().hex  # 例："3f2a9c..."（32文字）
    with connect() as conn:
        conn.execute(
            "INSERT INTO users (user_id, name, gender, avatar, created_at)"
            " VALUES (?, ?, ?, ?, ?)",
            (
                user_id,
                name,
                gender,
                json.dumps(avatar, ensure_ascii=False),
                datetime.now(timezone.utc).isoformat(),
            ),
        )
    conn.close()
    return user_id


def get_user(user_id: str) -> dict | None:
    """ユーザー1人分を辞書で返す。いなければ None。

    返す形：{"user_id", "name", "gender", "avatar"(dict), "color", "level", "created_at"}
    """
    with connect() as conn:
        row = conn.execute(
            "SELECT * FROM users WHERE user_id = ?", (user_id,)
        ).fetchone()
    conn.close()
    if row is None:
        return None
    user = dict(row)
    user["avatar"] = json.loads(user["avatar"])  # 文字列 → dict に戻す
    return user


def save_judge_result(user_id: str, color: str, level: int) -> bool:
    """声の判定結果（色とレベル）をユーザーに保存する。

    らいとの POST /media が judge.evaluate() の結果を渡して呼ぶ：
        result = judge.evaluate(audio_path, text, gender)
        db.save_judge_result(user_id, result["color"], result["level"])

    ユーザーがいれば True、いなければ False を返す。撮り直したら上書きされる。
    """
    with connect() as conn:
        cur = conn.execute(
            "UPDATE users SET color = ?, level = ? WHERE user_id = ?",
            (color, level, user_id),
        )
    conn.close()
    return cur.rowcount == 1


# ---------------------------------------------------------------------------
# 4. 位置
# ---------------------------------------------------------------------------
def save_location(
    user_id: str, lat: float, lng: float, measured_at: float, received_at: float
) -> None:
    """ユーザーの最新位置を保存する（前の位置は上書き）。"""
    with connect() as conn:
        conn.execute(
            "INSERT INTO locations (user_id, lat, lng, measured_at, received_at)"
            " VALUES (?, ?, ?, ?, ?)"
            " ON CONFLICT(user_id) DO UPDATE SET"
            "   lat = excluded.lat, lng = excluded.lng,"
            "   measured_at = excluded.measured_at, received_at = excluded.received_at",
            (user_id, lat, lng, measured_at, received_at),
        )
    conn.close()


def get_recent_locations(since: float, exclude_user_id: str) -> list[dict]:
    """since（Unix 秒）以降に位置を送ってきた人の位置一覧。自分は除く。

    返す形：[{"user_id", "lat", "lng"}, ...]
    """
    with connect() as conn:
        rows = conn.execute(
            "SELECT user_id, lat, lng FROM locations"
            " WHERE received_at >= ? AND user_id != ?",
            (since, exclude_user_id),
        ).fetchall()
    conn.close()
    return [dict(r) for r in rows]


# ---------------------------------------------------------------------------
# 5. すれちがい
# ---------------------------------------------------------------------------
def add_passing(user_id: str, other_id: str, date: str, now: float) -> bool:
    """user_id と other_id のすれちがいを date の日付で記録する（両方向の2行）。

    その日すでに記録があれば何もしない（1日1回）。
    新しく記録したら True、すでにあったら False を返す。
    """
    with connect() as conn:
        cur = conn.executemany(
            # INSERT OR IGNORE：UNIQUE に引っかかる（その日もう記録がある）なら無視する
            "INSERT OR IGNORE INTO passings (user_id, other_id, date, created_at)"
            " VALUES (?, ?, ?, ?)",
            [(user_id, other_id, date, now), (other_id, user_id, date, now)],
        )
    conn.close()
    return cur.rowcount > 0


def pop_new_passings(user_id: str) -> list[str]:
    """まだ自分のスマホに知らせていないすれちがい相手の user_id 一覧を返し、
    「知らせた」に変える。

    相手側が位置を送ったタイミングで記録された分も、次に自分が位置を送ったときに
    ここで受け取れる（両方のスマホであいさつ演出が出る）。
    """
    with connect() as conn:
        # 「知らせた」に変えた行の other_id だけをそのまま返す（読む＋変えるを1回で）。
        # 2回に分けると、その間に増えた行が「返さないまま知らせた扱い」になってしまう。
        rows = conn.execute(
            "UPDATE passings SET notified = 1 WHERE user_id = ? AND notified = 0"
            " RETURNING other_id, created_at",
            (user_id,),
        ).fetchall()
    conn.close()
    # RETURNING は並び順を決められないので、Python で古い順に並べる
    rows.sort(key=lambda r: r["created_at"])
    # 同じ相手が複数日ぶん溜まっていても1回だけ返す
    return list(dict.fromkeys(r["other_id"] for r in rows))


def list_passings(user_id: str) -> list[dict]:
    """自分がすれちがった相手の一覧（すれちがい回数画面用）。新しい順。

    返す形：[{"user_id", "name", "count", "last_date"}, ...]
      count     … その相手とすれちがった回数（日数）
      last_date … 最後にすれちがった日（"2026-12-09"）
    """
    with connect() as conn:
        rows = conn.execute(
            "SELECT p.other_id AS user_id, u.name AS name,"
            "       COUNT(*) AS count, MAX(p.date) AS last_date"
            " FROM passings p JOIN users u ON u.user_id = p.other_id"
            " WHERE p.user_id = ?"
            " GROUP BY p.other_id"
            " ORDER BY MAX(p.created_at) DESC",
            (user_id,),
        ).fetchall()
    conn.close()
    return [dict(r) for r in rows]


def delete_passings_on(date: str, user_id: str | None = None) -> int:
    """date の日のすれちがい記録を消す（デバッグ用：1日1回の制限を解除する）。

    user_id を渡すとその人が関わる記録だけ、None なら全員分を消す。
    消した行数を返す。
    """
    with connect() as conn:
        if user_id is None:
            cur = conn.execute("DELETE FROM passings WHERE date = ?", (date,))
        else:
            cur = conn.execute(
                "DELETE FROM passings WHERE date = ? AND (user_id = ? OR other_id = ?)",
                (date, user_id, user_id),
            )
    conn.close()
    return cur.rowcount


def list_other_user_ids(user_id: str) -> list[str]:
    """自分以外の全ユーザーの user_id（デバッグ用：すれちがう相手を選ぶ）。"""
    with connect() as conn:
        rows = conn.execute(
            "SELECT user_id FROM users WHERE user_id != ?", (user_id,)
        ).fetchall()
    conn.close()
    return [r["user_id"] for r in rows]
