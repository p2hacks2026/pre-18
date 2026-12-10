"""サーバー全体の設定（担当：けんじ）

設定値はすべてここに集める。他のファイルは `from app.core import config` して
`config.DB_PATH` のように参照する。

値は環境変数で上書きできる（例：PowerShell なら `$env:PASSING_RADIUS_M = "100"`）。
発表当日に会場で調整したい値は、コードを書き換えずに環境変数で変えられるようにしておく。
"""

import os
from pathlib import Path

# server/ フォルダの場所（このファイルは server/app/core/config.py にある）
SERVER_DIR = Path(__file__).resolve().parents[2]

# 【変更ポイント】データ（DB・動画・音声）を置くフォルダ。
# 既定は server/data/。Git には上げない（server/.gitignore で除外済み）。
DATA_DIR = Path(os.environ.get("DATA_DIR", SERVER_DIR / "data"))

# 【変更ポイント】SQLite のデータベースファイル。消すとユーザーが全員消える。
DB_PATH = Path(os.environ.get("DB_PATH", DATA_DIR / "app.db"))

# 【変更ポイント】アップロードされたファイル（動画・音声・モーション）の保存先。
# ユーザーごとに MEDIA_DIR/<user_id>/ が作られる。
MEDIA_DIR = Path(os.environ.get("MEDIA_DIR", DATA_DIR / "media"))

# 保存したファイルを配信する URL の先頭部分。
# 例：MEDIA_DIR/abc/video.mp4 → http://<サーバー>/files/abc/video.mp4
MEDIA_URL_PREFIX = "/files"

# ---------------------------------------------------------------------------
# すれちがい（routers/passing.py で使う）
# ---------------------------------------------------------------------------

# 【変更ポイント】すれちがい判定の半径（メートル）。この距離以内にいたらすれちがい。
# 屋内は GPS が数十メートルずれるので、発表当日は大きめ（例：200）にする。
PASSING_RADIUS_M = float(os.environ.get("PASSING_RADIUS_M", "50"))

# 【変更ポイント】位置の有効時間（秒）。最後に位置を送ってからこの時間を過ぎた人は、
# アプリを閉じたとみなして照合しない。Unity 側の送信間隔より長くしておく。
LOCATION_TTL_SEC = int(os.environ.get("LOCATION_TTL_SEC", "120"))

# 【変更ポイント】「1日」の区切りに使う時差（時間）。日本時間なら 9。
# 日本時間の 0:00 を過ぎると、同じ相手と再びすれちがえる。
TIMEZONE_OFFSET_HOURS = int(os.environ.get("TIMEZONE_OFFSET_HOURS", "9"))

# 【変更ポイント】デモ用デバッグAPI（/debug/...）を使えるようにするか。
# "0" にすると /debug/... は 404 を返す。サーバーを外に公開するときは "0" にする。
DEBUG_API_ENABLED = os.environ.get("DEBUG_API_ENABLED", "1") == "1"
