"""音声の数値を取り出す（担当：まっちゃん）

numpy と soundfile だけで計算する（重いライブラリを使わず、どの PC でも動くようにするため）。
取り出す数値：音量・叫んでいる時間・声の高さと抑揚・声の明るさ・声の荒さ。
"""

from __future__ import annotations

import numpy as np
import soundfile as sf

from . import criteria as C


def load_audio(path: str) -> tuple[np.ndarray, int]:
    """wav を読み込んでモノラルの float32 にする。"""
    y, sr = sf.read(path, dtype="float32", always_2d=True)
    return y.mean(axis=1), sr


def _frames(y: np.ndarray, frame_len: int, hop: int) -> np.ndarray:
    """音声を少しずつずらしながら短いコマに切る。形は (コマ数, frame_len)。"""
    if len(y) < frame_len:
        y = np.pad(y, (0, frame_len - len(y)))
    count = 1 + (len(y) - frame_len) // hop
    idx = np.arange(frame_len)[None, :] + hop * np.arange(count)[:, None]
    return y[idx]


def _db(x: np.ndarray) -> np.ndarray:
    return 20.0 * np.log10(np.maximum(x, 1e-10))


def _a_weighted_db(frames: np.ndarray, sr: int) -> np.ndarray:
    """コマごとの A特性の音量（dB）。コマどうしを比べるためだけに使う。"""
    n = frames.shape[1]
    f2 = np.fft.rfftfreq(n, 1.0 / sr) ** 2
    weight = (12194.0**2 * f2**2) / (
        (f2 + 20.6**2) * np.sqrt((f2 + 107.7**2) * (f2 + 737.9**2)) * (f2 + 12194.0**2)
    )
    mag = np.abs(np.fft.rfft(frames * np.hanning(n), axis=1)) * weight
    return _db(np.sqrt(np.mean(mag**2, axis=1)))


def _frame_pitch(frame: np.ndarray, sr: int) -> tuple[float, float]:
    """1コマの声の高さ（Hz）と周期性（0〜1）。正規化自己相関で求める。"""
    x = frame - frame.mean()
    n = len(x)
    spec = np.fft.rfft(x, 2 * n)
    ac = np.fft.irfft(spec * np.conj(spec))[:n]
    # ずらした2つの区間それぞれのエネルギーで割って 0〜1 にする
    energy = np.cumsum(x * x)
    head = energy[::-1]  # x[0:n-tau] のエネルギー
    tail = energy[-1] - np.concatenate(([0.0], energy[:-1]))  # x[tau:n] のエネルギー
    norm = ac / np.sqrt(np.maximum(head * tail, 1e-20))

    lo = max(int(sr / C.PITCH_MAX_HZ), 1)
    hi = min(int(sr / C.PITCH_MIN_HZ), n - 1)  # 下で norm[hi] まで見る
    if hi <= lo:
        return float("nan"), 0.0
    # 山の頂点（両隣より大きい所）だけを候補にする。
    # 風のような低い雑音は山が無くなだらかに下がるだけなので、ここで声から外れる。
    mid = norm[lo:hi]
    peaks = lo + np.flatnonzero((mid >= norm[lo - 1 : hi - 1]) & (mid > norm[lo + 1 : hi + 1]))
    if len(peaks) == 0:
        return float("nan"), 0.0
    best = float(norm[peaks].max())
    # 1オクターブ低く間違えないよう、最大値の9割を超える最初の山を選ぶ
    tau = int(peaks[np.argmax(norm[peaks] >= 0.9 * best)])
    # 山の頂点を左右の値から補間して細かく求める
    a, b, c = norm[tau - 1], norm[tau], norm[tau + 1]
    denom = a - 2 * b + c
    offset = 0.5 * (a - c) / denom if denom != 0 else 0.0
    return sr / (tau + offset), best


def _fix_octave_jumps(pitches: np.ndarray) -> np.ndarray:
    """1オクターブ上下に取り違えた値を直す。

    前後 OCTAVE_FIX_FRAMES コマの中央値と比べて、オクターブ単位で一番近い高さに寄せる。
    ゆっくりした本当の上がり下がりは中央値もついていくので残り、急に跳ねた所だけ直る。
    """
    if len(pitches) < 3:
        return pitches
    half = C.OCTAVE_FIX_FRAMES // 2
    log = np.log2(pitches)
    padded = np.pad(log, half, mode="edge")
    local = np.array([np.median(padded[i : i + 2 * half + 1]) for i in range(len(log))])
    return 2.0 ** (log - np.round(log - local))


def extract(audio_path: str, gender: str) -> dict:
    """音声ファイルから判定用の数値を取り出す。

    返す dict（単位つき）：
      total_sec        ファイル全体の長さ
      duration_sec     叫んでいる時間（音が出ているコマの合計）
      loudness_db      叫んでいる間の平均音量（dBFS。0 が最大）
      peak_db          一番大きい瞬間の音量（dBFS）
      pitch_hz         声の高さの中央値（ささやきなど、わからなければ None）
      pitch_st         普段の声（性別ごとの基準）から何半音高いか
      pitch_range_st   抑揚の大きさ（声の高さの 10%〜90% の幅、半音）
      voiced_ratio     叫んでいる時間のうち、はっきり声が出ていた割合
      clarity          声の澄み具合（0〜1。HNR の代わり。ささやき・ハスキーほど小さい）
      centroid_hz      声の明るさ（スペクトル重心）
      flatness         声の荒さ・かすれ（スペクトル平坦度。雑音っぽいほど大きい）
    """
    y, sr = load_audio(audio_path)
    frame_len = int(C.FRAME_SEC * sr)
    hop = int(C.HOP_SEC * sr)
    frames = _frames(y, frame_len, hop)

    rms_db = _db(np.sqrt(np.mean(frames**2, axis=1)))
    a_db = _a_weighted_db(frames, sr)
    active = (rms_db > C.SILENCE_DB) & (a_db > a_db.max() - C.ACTIVE_FROM_PEAK_DB)

    result = {
        "total_sec": len(y) / sr,
        "duration_sec": float(active.sum()) * C.HOP_SEC,
        "loudness_db": float(rms_db[active].mean()) if active.any() else C.SILENCE_DB,
        "peak_db": float(_db(np.array([np.abs(y).max() if len(y) else 0.0]))[0]),
        "pitch_hz": None,
        "pitch_st": None,
        "pitch_range_st": None,
        "voiced_ratio": 0.0,
        "clarity": 0.0,
        "centroid_hz": None,
        "flatness": None,
    }
    if not active.any():
        return result

    act = frames[active]

    # 声の高さ
    pitches = []
    voiced = 0
    periodicities = []
    for f in act:
        hz, periodicity = _frame_pitch(f, sr)
        periodicities.append(max(periodicity, 0.0))
        if periodicity >= C.VOICED_THRESHOLD and np.isfinite(hz):
            voiced += 1
            if hz < C.HIGH_PITCH_HZ or periodicity >= C.HIGH_PITCH_THRESHOLD:
                pitches.append(hz)
    result["voiced_ratio"] = voiced / len(act)
    # 声の澄み具合：声が周期的（倍音が整っている）ほど 1 に近く、息漏れ・ささやき・ノイズほど 0 に近い
    result["clarity"] = float(np.mean(periodicities))
    if len(pitches) >= C.PITCH_MIN_RATIO * len(act) and pitches:
        pitches = _fix_octave_jumps(np.array(pitches))
        base = C.GENDER_BASE_HZ.get(gender, C.GENDER_BASE_HZ["other"])
        st = 12.0 * np.log2(pitches / base)
        result["pitch_hz"] = float(np.median(pitches))
        result["pitch_st"] = float(np.median(st))
        result["pitch_range_st"] = float(np.percentile(st, 90) - np.percentile(st, 10))

    # 声の明るさ・荒さ（コマごとのスペクトルを平均する）
    mag = np.abs(np.fft.rfft(act * np.hanning(frame_len), axis=1)) + 1e-10
    freqs = np.fft.rfftfreq(frame_len, 1.0 / sr)
    centroid = (mag * freqs).sum(axis=1) / mag.sum(axis=1)
    flatness = np.exp(np.log(mag).mean(axis=1)) / mag.mean(axis=1)
    result["centroid_hz"] = float(np.mean(centroid))
    result["flatness"] = float(np.mean(flatness))
    return result


def text_features(text: str) -> dict:
    """本人が入力した叫びのテキストから点数を出す（0〜1）。"""
    text = text or ""
    exclamation = sum(text.count(c) for c in "！!")
    long_vowel = sum(text.count(c) for c in "ー〜~")
    # 同じ文字の連続（「おおお」なら2回と数える）
    long_vowel += sum(1 for a, b in zip(text, text[1:]) if a == b and a not in "！!ー〜~")
    letters = [c for c in text if not c.isspace() and c not in "！!？?ー〜~、。,."]
    katakana = sum(1 for c in letters if "゠" <= c <= "ヿ")
    katakana_ratio = katakana / len(letters) if letters else 0.0

    parts = {
        "exclamation": min(exclamation / C.TEXT_EXCLAMATION_MAX, 1.0),
        "long_vowel": min(long_vowel / C.TEXT_LONG_VOWEL_MAX, 1.0),
        "katakana": katakana_ratio,
    }
    score = sum(C.TEXT_WEIGHTS[k] * v for k, v in parts.items())
    return {
        "exclamation_count": exclamation,
        "long_vowel_count": long_vowel,
        "katakana_ratio": katakana_ratio,
        "text_score": score,
    }
