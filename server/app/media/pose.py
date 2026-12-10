"""動画 → 姿勢推定 → motion.json（担当：らいと）

MediaPipe の world landmarks（単位 m、腰中心の 33 点）を、変換せずそのまま並べて保存する。
ボーン回転への変換は Unity 側（ShoutPlayer）が行う。
"""

import json
import urllib.request
from pathlib import Path

import cv2
import mediapipe as mp
from mediapipe.tasks.python import BaseOptions, vision

from app.core import config

# lite より遅い（約7秒の動画で20秒強）が、上体の傾きのずれと手足の震えが小さい
MODEL_URL = ("https://storage.googleapis.com/mediapipe-models/pose_landmarker/"
             "pose_landmarker_heavy/float16/latest/pose_landmarker_heavy.task")
MODEL_PATH = config.DATA_DIR / "models" / "pose_landmarker_heavy.task"
POINTS = 33


def _ensure_model() -> Path:
    if not MODEL_PATH.exists():  # 初回だけダウンロード（Git には上げない）
        MODEL_PATH.parent.mkdir(parents=True, exist_ok=True)
        tmp = MODEL_PATH.with_suffix(".part")
        urllib.request.urlretrieve(MODEL_URL, tmp)
        tmp.replace(MODEL_PATH)
    return MODEL_PATH


def extract_motion(video_path: str, out_path: str) -> int:
    """video_path の動画から out_path に motion.json を書く。コマ数を返す。人が全く映らなければ ValueError。"""
    cap = cv2.VideoCapture(video_path)
    if not cap.isOpened():
        raise ValueError("cannot open video")
    fps = cap.get(cv2.CAP_PROP_FPS)
    if not fps or fps <= 0:  # shortcut: fps が取れない動画は 30 とみなす、実機の動画で崩れたら見直す
        fps = 30.0

    options = vision.PoseLandmarkerOptions(
        base_options=BaseOptions(model_asset_path=str(_ensure_model())),
        running_mode=vision.RunningMode.VIDEO,
    )
    frames: list = []
    found = False
    with vision.PoseLandmarker.create_from_options(options) as landmarker:
        i = 0
        while True:
            ok, bgr = cap.read()
            if not ok:
                break
            image = mp.Image(image_format=mp.ImageFormat.SRGB, data=cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB))
            result = landmarker.detect_for_video(image, int(i * 1000 / fps))
            if result.pose_world_landmarks:
                frames.append([[p.x, p.y, p.z] for p in result.pose_world_landmarks[0]])
                found = True
            else:  # 映っていないコマは直前の値で埋める（最初のコマは 0 埋め）
                frames.append(frames[-1] if frames else [[0.0, 0.0, 0.0]] * POINTS)
            i += 1
    cap.release()

    if not found:
        raise ValueError("no person in video")
    Path(out_path).write_text(json.dumps({"format": "mediapipe33", "fps": fps, "frames": frames}), encoding="utf-8")
    return len(frames)
