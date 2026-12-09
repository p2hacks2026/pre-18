import wave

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


@router.get("/{user_id}")
def info(user_id: str):
    try:
        video, audio, motion = (storage.file_path(user_id, n) for n in ("video.mp4", "audio.wav", "motion.json"))
    except ValueError:
        raise HTTPException(400, "bad user_id")
    if not (video.exists() and audio.exists()):
        raise HTTPException(404, "not found")
    try:
        with wave.open(str(audio)) as w:
            duration = w.getnframes() / w.getframerate()
    except (wave.Error, EOFError):  # 短い壊れたファイルは EOFError
        raise HTTPException(422, "audio is not wav")
    return {
        "video_url": storage.file_url(user_id, video.name),
        "audio_url": storage.file_url(user_id, audio.name),
        "motion_url": storage.file_url(user_id, motion.name) if motion.exists() else None,  # 姿勢推定が出来るまで null
        "duration": duration,
    }
