"""サーバーの入口（担当：けんじ）

ここでは「ルーター（API のまとまり）の登録」と「起動時の準備」だけをする。
API の中身は app/routers/ の各ファイルに書く。

起動方法は server/README.md を参照。
"""

from contextlib import asynccontextmanager

from fastapi import FastAPI
from fastapi.staticfiles import StaticFiles

from app.core import config, db
from app.routers import battles, media, passing, users


@asynccontextmanager
async def lifespan(app: FastAPI):
    # サーバー起動時に1回だけ実行される
    db.init_db()
    config.MEDIA_DIR.mkdir(parents=True, exist_ok=True)
    yield
    # （ここに書いた処理はサーバー終了時に実行される）


app = FastAPI(title="P2 Shout Server", lifespan=lifespan)

# 【変更ポイント】ルーターの登録。新しい routers/xxx.py を作ったら、
# 上の import に足して、ここに app.include_router(xxx.router) を1行足す。
app.include_router(users.router)
app.include_router(passing.router)
app.include_router(battles.router)  # 対戦結果
app.include_router(media.router)    # らいと：動画・音声　

# 保存したファイル（動画・音声・モーション）を /files/... の URL で配信する
app.mount(
    config.MEDIA_URL_PREFIX,
    StaticFiles(directory=config.MEDIA_DIR, check_dir=False),
    name="files",
)


@app.get("/health")
def health():
    """サーバーが動いているかの確認用。スマホから繋がるかを試すときに使う。"""
    return {"status": "ok"}
