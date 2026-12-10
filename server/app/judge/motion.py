"""動きの数値を取り出す（担当：まっちゃん）

らいとの media/ が作る motion.json（MediaPipe の 33 点、単位 m、腰が中心）を読む。
腰が中心なので、ジャンプや走り回る動き（体ごとの移動）は測れない。
"""

from __future__ import annotations

import json
import logging
from pathlib import Path

import numpy as np

from . import criteria as C

log = logging.getLogger(__name__)

# MediaPipe Pose の点の番号
WRISTS = [15, 16]
ANKLES = [27, 28]


def extract(motion_path: str | None) -> dict | None:
    """動きの数値。測れないときは None（判定は声だけで行う）。

    返す dict（単位つき）：
      motion_speed    激しさ。手首・足首のうち速い2つの平均の速さ（m/秒）の、上位の値
      motion_reach    手首が腰から離れた距離（m）の、上位の値
      motion_stance   足首どうしの距離（m）の、上位の値
    """
    if motion_path is None:
        return None
    try:
        return _extract(json.loads(Path(motion_path).read_text(encoding="utf-8")))
    except Exception:  # 動きが読めなくても、声の判定は止めない
        log.exception("動きを使わずに判定します")
        return None


def _extract(data: dict) -> dict | None:
    fps = float(data["fps"])
    p = np.asarray(data["frames"], dtype=float)
    if p.ndim != 3 or p.shape[1:] != (33, 3) or not np.isfinite(p).all() or not (np.isfinite(fps) and fps > 0):
        raise ValueError("motion.json の形がおかしい")
    xy = p[:, :, :2]  # 奥行き（z）は推定のぶれが大きいので使わない

    # 人が映っていないコマは、最初なら全部 0、途中なら直前と同じ値で埋まっている
    seen = np.any(xy != 0, axis=(1, 2))
    seen[1:] &= np.any(p[1:] != p[:-1], axis=(1, 2))
    if seen.sum() < C.MOTION_MIN_SEC * fps:
        return None

    pts = xy[:, WRISTS + ANKLES]
    speed = []
    step = max(1, round(C.MOTION_STEP_SEC * fps))
    width = max(1, round(C.MOTION_SMOOTH_SEC * fps))
    kernel = np.ones(width) / width
    # 映っている区間ごとに計算する（映っていない間をまたぐと、瞬間移動に見えるため）
    edges = np.flatnonzero(np.diff(np.concatenate(([0], seen.astype(int), [0]))))
    for start, end in zip(edges[::2], edges[1::2]):
        run = pts[start:end]
        if len(run) < width + step:
            continue
        # 細かいぶれをならしてから速さを測る
        smooth = np.apply_along_axis(lambda v: np.convolve(v, kernel, mode="valid"), 0, run)
        v = np.linalg.norm(smooth[step:] - smooth[:-step], axis=2) * fps / step
        speed.append(np.sort(v, axis=1)[:, -2:].mean(axis=1))
    if not speed:
        return None

    reach = np.linalg.norm(xy[seen][:, WRISTS], axis=2).mean(axis=1)
    stance = np.linalg.norm(xy[seen][:, ANKLES[0]] - xy[seen][:, ANKLES[1]], axis=1)
    top = C.MOTION_PERCENTILE
    return {
        "motion_speed": float(np.percentile(np.concatenate(speed), top)),
        "motion_reach": float(np.percentile(reach, top)),
        "motion_stance": float(np.percentile(stance, top)),
    }
