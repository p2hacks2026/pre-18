import os
from pathlib import Path

from fastapi import APIRouter, File, Form, HTTPException, UploadFile

router = APIRouter(prefix="/media")

# shortcut: イハの core/ ができるまでローカルに保存。できたら置き換える。
ROOT = Path(os.environ.get("MEDIA_DIR", "data/media"))
MAX_BYTES = 20 * 1024 * 1024


@router.post("/{user_id}")
async def upload(user_id: str, video: UploadFile = File(...), audio: UploadFile = File(...),
                 text: str = Form("")):
    if not user_id.replace("-", "").replace("_", "").isalnum():
        raise HTTPException(400, "bad user_id")
    d = ROOT / user_id
    d.mkdir(parents=True, exist_ok=True)
    for f, name in ((video, "video.mp4"), (audio, "audio.wav")):
        data = await f.read()
        if len(data) > MAX_BYTES:
            raise HTTPException(413, f"{name} too large")
        (d / name).write_bytes(data)
    (d / "text.txt").write_text(text, encoding="utf-8")
    return {"status": "ok"}
