from fastapi import APIRouter, File, Form, HTTPException, UploadFile

from app.core import storage

router = APIRouter(prefix="/media")
MAX_BYTES = 20 * 1024 * 1024


@router.post("/{user_id}")
async def upload(user_id: str, video: UploadFile = File(...), audio: UploadFile = File(...),
                 text: str = Form("")):
    for f in (video, audio):
        if f.size is not None and f.size > MAX_BYTES:
            raise HTTPException(413, "file too large")
    try:
        await storage.save_upload(user_id, "video.mp4", video)
        await storage.save_upload(user_id, "audio.wav", audio)
        storage.save_bytes(user_id, "text.txt", text.encode("utf-8"))
    except ValueError:  # storage が使えない user_id を拒否した時
        raise HTTPException(400, "bad user_id")
    return {"status": "ok"}
