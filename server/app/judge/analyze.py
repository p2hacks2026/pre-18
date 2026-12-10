"""サンプルの数値を一覧にする（判定基準の調整用、担当：まっちゃん）

使い方（server/ フォルダで、仮想環境に入った状態で）：
    python -m app.judge.analyze                       # data/judge_samples/ の wav を全部見る
    python -m app.judge.analyze <フォルダ> --gender male

サンプルの置き方：
    data/judge_samples/
      male_oogoe.wav      ← 録音（ファイル名が male_ / female_ / other_ で始まると性別として使う）
      male_oogoe.txt      ← 叫んだ言葉（無くてもよい）
      male_oogoe.json     ← 動き（motion.json。無くてもよい）
結果は画面に表と、同じフォルダの results.csv に出す。
data/ は Git に上げないので、音声はチームの共有ドライブなどで回す。
"""

from __future__ import annotations

import argparse
import csv
from pathlib import Path

from app import judge
from app.core import config

COLUMNS = [
    ("file", "ファイル"),
    ("gender", "性別"),
    ("level", "Lv"),
    ("spirit", "気合度"),
    ("effect", "エフェクト"),
    ("move_name", "技名"),
    ("total_score", "合計点"),
    ("loudness_db", "音量dB"),
    ("duration_sec", "長さ秒"),
    ("pitch_hz", "高さHz"),
    ("pitch_st", "基準+半音"),
    ("pitch_range_st", "抑揚半音"),
    ("voiced_ratio", "有声率"),
    ("clarity", "澄み具合"),
    ("centroid_hz", "明るさHz"),
    ("flatness", "荒さ"),
    ("text_score", "テキスト点"),
    ("motion_speed", "動き速さ"),
    ("motion_reach", "腕の広がり"),
    ("motion_stance", "足の開き"),
    ("arousal", "興奮度"),
    ("valence", "ポジ度"),
]


def _row(path: Path, gender_opt: str | None) -> dict:
    gender = gender_opt or next((g for g in judge.GENDERS if path.stem.startswith(g + "_")), "other")
    txt_path = path.with_suffix(".txt")
    text = txt_path.read_text(encoding="utf-8").strip() if txt_path.exists() else ""
    motion_path = path.with_suffix(".json")
    r = judge.analyze(str(path), text, gender, str(motion_path) if motion_path.exists() else None)
    row = {"file": path.name, "gender": gender, "level": r["level"],
           "spirit": r["spirit"], "effect": r["effect"], "move_name": r["move_name"],
           "total_score": r["total_score"]}
    row.update(r["features"])
    row.update(r["text"])
    row.update(r["motion"] or {})
    row.update(r["emotion"] or {})
    return row


def _fmt(v) -> str:
    if v is None:
        return "-"
    if isinstance(v, float):
        return f"{v:.2f}"
    return str(v)


def main() -> None:
    parser = argparse.ArgumentParser(description="叫び声サンプルの数値を一覧にする")
    parser.add_argument("folder", nargs="?", default=str(config.DATA_DIR / "judge_samples"))
    parser.add_argument("--gender", choices=judge.GENDERS, help="全ファイルをこの性別として扱う")
    args = parser.parse_args()

    folder = Path(args.folder)
    wavs = sorted(folder.glob("*.wav"))
    if not wavs:
        print(f"wav が見つかりません: {folder}")
        return

    rows = [_row(p, args.gender) for p in wavs]

    print("\t".join(label for _, label in COLUMNS))
    for row in rows:
        print("\t".join(_fmt(row.get(key)) for key, _ in COLUMNS))

    out = folder / "results.csv"
    with out.open("w", newline="", encoding="utf-8-sig") as f:  # Excel で文字化けしないよう BOM 付き
        w = csv.writer(f)
        w.writerow([label for _, label in COLUMNS])
        for row in rows:
            w.writerow([_fmt(row.get(key)) for key, _ in COLUMNS])
    print(f"\n保存しました: {out}")


if __name__ == "__main__":
    main()
