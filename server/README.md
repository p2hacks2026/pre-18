# サーバー（FastAPI）

## 起動方法（Windows / PowerShell）
Python は 3.10 以上。
```powershell
cd server
py -m venv .venv                                         # 最初の1回だけ：仮想環境を作る
.venv\Scripts\python -m pip install -r requirements.txt  # 最初の1回と、requirements.txt が変わったとき
.venv\Scripts\python -m uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```
- `.venv\Scripts\python` を直接呼ぶので、`Activate.ps1`（PC によっては実行が禁止されている）は使わなくてよい。
- `--reload`：コードを保存すると自動で再起動する。
- `--host 0.0.0.0`：同じ Wi-Fi のスマホからつなげるようにする。
- ブラウザで http://localhost:8000/docs を開くと、API を画面から試せる。

## スマホから使う本番サーバー（けんじの PC＋ngrok）
ngrok で https の固定 URL を付けて公開する。**URL はリポジトリに書かない**（チームのチャットで共有）。

最初の1回だけ：
1. https://dashboard.ngrok.com/signup でアカウントを作る。
2. `winget install ngrok.ngrok` で入れて、`ngrok update` で最新版にする（古いと接続を断られる）。
3. ダッシュボードの Authtoken をコピーして `ngrok config add-authtoken <トークン>`。トークンは Git やチャットに載せない。
4. ダッシュボードの Domains で、無料の固定ドメインを確認する。

毎回（窓を2つ開いたままにする）：
```powershell
# 窓1：サーバー（本番では --reload を付けない）
.venv\Scripts\python -m uvicorn app.main:app --host 0.0.0.0 --port 8000
# 窓2：公開
ngrok http --url=<固定ドメイン> 8000
```
- スマホで `https://<固定ドメイン>/health` が `{"status":"ok"}` になれば OK。
- `ERR_NGROK_3200`（endpoint is offline）：窓2の ngrok が動いていない。PC のスリープでも切れるので、使う間はスリープしない設定にする。
- Unity からの通信にはヘッダー `ngrok-skip-browser-warning: true` を付ける（無いと警告ページが返ることがある）。

## フォルダ
```
server/
  app/main.py          ルーター登録のみ（けんじ）
  app/core/config.py   設定（保存先・すれちがい判定半径など）（けんじ）
  app/core/db.py       DB の読み書き（けんじ）
  app/core/storage.py  ファイル保存・URL 作成（けんじ）
  app/routers/users.py   ユーザー登録 API（けんじ）
  app/routers/passing.py すれちがい API・デモ用デバッグ API（けんじ）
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
