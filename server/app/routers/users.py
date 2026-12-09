"""ユーザー登録 API（担当：イハ）

  POST /users           … 登録する。けんじのキャラメイク画面が呼ぶ。
  GET  /users/{user_id} … 1人分の情報を返す。広場・ダンジョンなどで使う。

送る・返す形は CLAUDE.md の「受け渡し形式」に合わせている。
形を変えるときは、先に CLAUDE.md を更新してけんじに知らせる。
"""

from typing import Literal

from fastapi import APIRouter, HTTPException
from pydantic import BaseModel, Field

from app.core import db

router = APIRouter(tags=["users"])


# --- 送る形・返す形（FastAPI がこれを見て、形が違えば自動で 422 エラーを返す） ---

class CreateUserRequest(BaseModel):
    # 【変更ポイント】名前の長さ制限
    name: str = Field(min_length=1, max_length=20)
    # 【変更ポイント】性別の選択肢を増やすなら、まっちゃんの判定基準も合わせる
    gender: Literal["male", "female", "other"]
    # 見た目の設定。中身の形はけんじが決める（サーバーはそのまま保存して返すだけ）
    avatar: dict


class CreateUserResponse(BaseModel):
    user_id: str


class UserResponse(BaseModel):
    name: str
    avatar: dict
    color: str | None  # 判定前（まだ叫びを登録していない）は null
    level: int | None  # 同上


# --- API 本体 ---

@router.post("/users", response_model=CreateUserResponse)
def create_user(body: CreateUserRequest):
    user_id = db.create_user(body.name, body.gender, body.avatar)
    return {"user_id": user_id}


@router.get("/users/{user_id}", response_model=UserResponse)
def get_user(user_id: str):
    user = db.get_user(user_id)
    if user is None:
        raise HTTPException(status_code=404, detail="user not found")
    # response_model に無い項目（gender など）は自動で除かれる
    return user
