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
        # 撮り直しで姿勢推定が失敗しても、前の動きが新しい声と混ざらないように先に消す
        storage.file_path(user_id, "motion.json").unlink(missing_ok=True)
        await storage.save_upload(user_id, "video.mp4", video)
        await storage.save_upload(user_id, "audio.wav", audio)
        storage.save_bytes(user_id, "text.txt", text.encode("utf-8"))
    except ValueError:  # storage が使えない user_id を拒否した時
        raise HTTPException(400, "bad user_id")
    # 判定が動きも使うので、姿勢推定 → 判定の順。どちらも重いので別スレッドで（サーバーを止めない）
    try:  # 姿勢推定は失敗しても判定は続け、motion_url を null のままにする
        await run_in_threadpool(media.extract_motion, str(storage.file_path(user_id, "video.mp4")),
                                str(storage.file_path(user_id, "motion.json")))
    except Exception:
        logging.getLogger(__name__).exception("pose estimation failed")
    motion = storage.file_path(user_id, "motion.json")  # 姿勢推定に失敗した時は無い → 声だけで判定
    try:
        r = await run_in_threadpool(judge.evaluate, str(storage.file_path(user_id, "audio.wav")), text, user["gender"],
                                    str(motion) if motion.exists() else None)
    except Exception:  # 音声が読めない等。ファイルは保存済みのまま
        logging.getLogger(__name__).exception("judge failed")
        raise HTTPException(422, "could not judge audio")
    db.save_judge_result(user_id, r["level"], r["move_name"], r["spirit"], r["effect"], r.get("trait", "normal"))
    # 録画画面の技名表示用。level と spirit は分析の演出を変えるためだけに使い、アプリは数字を画面に出さない（イハが追加）
    return {"status": "ok", "move_name": r["move_name"], "trait": r.get("trait", "normal"),
            "level": r["level"], "spirit": r["spirit"]}


@router.post("/{user_id}/cheer")
async def upload_cheer(user_id: str, audio: UploadFile = File(...)):
    """応援の声（叫びとは別。判定はしない）。バトルで観客になった時に流れる。（イハが追加）"""
    if db.get_user(user_id) is None:
        raise HTTPException(404, "user not found")
    if audio.size is not None and audio.size > MAX_BYTES:
        raise HTTPException(413, "file too large")
    try:
        await storage.save_upload(user_id, "cheer.wav", audio)
    except ValueError:
        raise HTTPException(400, "bad user_id")
    return {"status": "ok"}


@router.get("/{user_id}/cheer")
def cheer_info(user_id: str):
    try:
        audio = storage.file_path(user_id, "cheer.wav")
    except ValueError:
        raise HTTPException(400, "bad user_id")
    if not audio.exists():
        raise HTTPException(404, "not found")
    try:
        with wave.open(str(audio)) as w:
            duration = w.getnframes() / w.getframerate()
    except (wave.Error, EOFError):
        raise HTTPException(422, "audio is not wav")
    return {"audio_url": f"{storage.file_url(user_id, audio.name)}?v={audio.stat().st_mtime_ns}", "duration": duration}


@router.get("/{user_id}/judge")
def judge_info(user_id: str):
    """自分の判定の結果（広場のネッシーと戦う時に使う。イハが追加）。アプリは数字を画面に出さない"""
    user = db.get_user(user_id)
    if user is None:
        raise HTTPException(404, "user not found")
    if user["level"] is None:
        raise HTTPException(404, "not judged yet")
    return {"level": user["level"], "spirit": user["spirit"], "move_name": user["move_name"],
            "effect": user["effect"], "trait": user.get("trait") or "normal"}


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
    def url(path):  # ?v=更新時刻：撮り直すと URL が変わり、アプリ側が古いキャッシュを使わない
        return f"{storage.file_url(user_id, path.name)}?v={path.stat().st_mtime_ns}"

    return {
        "video_url": url(video),
        "audio_url": url(audio),
        "motion_url": url(motion) if motion.exists() else None,  # 姿勢推定が出来るまで null
        "duration": duration,
    }
