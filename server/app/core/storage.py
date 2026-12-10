"""ファイル保存（担当：けんじ）

動画・音声・モーションのファイルを保存して、配信用の URL を作る。
保存先は config.MEDIA_DIR/<user_id>/<ファイル名>。

らいとの routers/media.py での使い方：
    path = await storage.save_upload(user_id, "video.mp4", video)  # 保存
    url  = storage.file_url(user_id, "video.mp4")                  # URL を作る
"""

import re
import shutil
from pathlib import Path

from fastapi import UploadFile

from app.core import config

# user_id とファイル名に使ってよい文字。
# "../" などで保存先フォルダの外に書き込まれるのを防ぐ。
_SAFE_NAME = re.compile(r"^[A-Za-z0-9_.-]+$")


def _check_name(name: str) -> None:
    if not _SAFE_NAME.match(name) or name in (".", ".."):
        raise ValueError(f"使えない名前です: {name!r}")


def user_dir(user_id: str) -> Path:
    """そのユーザーのファイルを置くフォルダ。無ければ作る。"""
    _check_name(user_id)
    path = config.MEDIA_DIR / user_id
    path.mkdir(parents=True, exist_ok=True)
    return path


def file_path(user_id: str, filename: str) -> Path:
    """保存先のパス（ファイルがあるかどうかは見ない）。"""
    _check_name(filename)
    return user_dir(user_id) / filename


async def save_upload(user_id: str, filename: str, upload: UploadFile) -> Path:
    """アップロードされたファイルを保存して、そのパスを返す。

    同じ名前のファイルがあれば上書きする（撮り直し用）。
    """
    dest = file_path(user_id, filename)
    with dest.open("wb") as f:
        shutil.copyfileobj(upload.file, f)
    await upload.close()
    return dest


def save_bytes(user_id: str, filename: str, data: bytes) -> Path:
    """バイト列をファイルに保存する（姿勢推定の結果など、自分で作ったデータ用）。"""
    dest = file_path(user_id, filename)
    dest.write_bytes(data)
    return dest


def file_url(user_id: str, filename: str) -> str:
    """スマホから取りに来るための URL（サーバーのアドレスを除いた部分）を返す。

    例："/files/<user_id>/video.mp4"
    Unity 側でサーバーのアドレスを前に付けて使う。
    """
    _check_name(user_id)
    _check_name(filename)
    return f"{config.MEDIA_URL_PREFIX}/{user_id}/{filename}"
