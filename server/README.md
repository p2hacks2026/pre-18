# サーバー（FastAPI）

## 起動方法（Windows / PowerShell）
```powershell
cd server
py -m venv .venv                      # 最初の1回だけ：仮想環境を作る
.venv\Scripts\Activate.ps1            # 毎回：仮想環境に入る
pip install -r requirements.txt       # 最初の1回と、requirements.txt が変わったとき
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```
- `--reload`：コードを保存すると自動で再起動する。
- `--host 0.0.0.0`：同じ Wi-Fi のスマホからつなげるようにする。
- ブラウザで http://localhost:8000/docs を開くと、API を画面から試せる。

## フォルダ
```
server/
  app/main.py          ルーター登録のみ（イハ）
  app/core/config.py   設定（保存先・すれちがい判定半径など）（イハ）
  app/core/db.py       DB の読み書き（イハ）
  app/core/storage.py  ファイル保存・URL 作成（イハ）
  app/routers/users.py   ユーザー登録 API（イハ）
  app/routers/passing.py すれちがい API・デモ用デバッグ API（イハ）
  app/routers/         API（ファイルごとに担当）
  app/media/           姿勢推定（らいと）
  app/judge/           音声解析・判定（まっちゃん）
  data/                DB とアップロードファイル（自動で作られる。Git には上げない）
```

## 他の担当の人が使う関数
```python
from app.core import db, storage

# ユーザー情報を取る（いなければ None）
user = db.get_user(user_id)          # user["gender"] など

# 判定結果を保存する（らいと：POST /media の中で）
db.save_judge_result(user_id, color="#FF0000", level=3)

# アップロードを保存して URL を作る（らいと）
path = await storage.save_upload(user_id, "video.mp4", video)
url = storage.file_url(user_id, "video.mp4")   # "/files/<user_id>/video.mp4"
```
