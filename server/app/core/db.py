"""データベース（担当：イハ）

SQLite（Python に最初から入っている、ファイル1つで動く DB）を使う。
DB の読み書きはすべてこのファイルの関数を通す。他の人は SQL を直接書かない。

構成：
  1. 接続     … connect()
  2. テーブル … init_db()   ← テーブルを足すときはここ
  3. ユーザー … create_user() / get_user() / save_judge_result()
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

            -- 【変更ポイント】すれちがい用のテーブルは routers/passing.py を作るときにここへ足す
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
