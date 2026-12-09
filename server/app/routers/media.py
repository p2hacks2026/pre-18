import logging
import wave

from fastapi import APIRouter, File, Form, HTTPException, UploadFile
from fastapi.concurrency import run_in_threadpool

from app import judge, media
from app.core import db, storage

router = APIRouter(prefix="/media")
MAX_BYTES = 20 * 1024 * 1024


@router.post("/{user_id}")
async def upload(user_id: str, video: UploadFile = File(...), audio: UploadFile = File(...),
                 text: str = Form("")):
    user = db.get_user(user_id)
    if user is None:
        raise HTTPException(404, "user not found")
    for f in (video, audio):
        if f.size is not None and f.size > MAX_BYTES:
            raise HTTPException(413, "file too large")
    try:
        await storage.save_upload(user_id, "video.mp4", video)
        await storage.save_upload(user_id, "audio.wav", audio)
        storage.save_bytes(user_id, "text.txt", text.encode("utf-8"))
    except ValueError:  # storage が使えない user_id を拒否した時
        raise HTTPException(400, "bad user_id")
    try:  # 判定は重いので別スレッドで（サーバーを止めない）
        r = await run_in_threadpool(judge.evaluate, str(storage.file_path(user_id, "audio.wav")), text, user["gender"])
    except Exception:  # 音声が読めない等。ファイルは保存済みのまま
        raise HTTPException(422, "could not judge audio")
    db.save_judge_result(user_id, r["color"], r["level"])
    try:  # 姿勢推定も別スレッドで。失敗しても判定結果は残し、motion_url を null のままにする
        await run_in_threadpool(media.extract_motion, str(storage.file_path(user_id, "video.mp4")),
                                str(storage.file_path(user_id, "motion.json")))
    except Exception:
        logging.getLogger(__name__).exception("pose estimation failed")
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
