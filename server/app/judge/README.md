# judge：声の判定（担当：まっちゃん）

叫び声（wav）と叫んだ言葉から **レベル**（1〜100）・**技名**・**気合度**（0〜20）・**エフェクトの種類** を決め、対戦の **戦いのキロク** を書く。
技名と気合度は Gemini が決める。使えないときは定型文と数値で決める（`words.py`）。キロクは今は定型文だけ。

```python
from app import judge
judge.evaluate(audio_path, text, gender, motion_path)
# {"level": 63, "move_name": "無限のうおおお波", "spirit": 12, "effect": "wave"}

story = judge.write_story(winner, loser)   # dict は move_name, text, color
story.replace("{A}", 勝った人の名前).replace("{B}", 負けた人の名前)
```

## Gemini（`gemini.py`）
- 環境変数 `GEMINI_API_KEY` があるときだけ使う。無ければ定型文で動く。キーは Git に上げない。
- 送るのは叫んだ言葉と声の特徴だけ（名前・性別・位置・音声・動画は送らない）。
- モデルは環境変数 `GEMINI_MODEL` で変えられる（既定は `gemini-3.5-flash-lite`）。
- 失敗や回数の上限超えのときは、サーバーの画面に「Gemini を使わずに続けます」と出る。

## 判定の材料
| 材料 | 中身 | 使い道 |
|---|---|---|
| 音声の数値（`features.py`） | 音量・叫んでいる時間・声の高さ（性別ごとの基準からの半音差）・抑揚・澄み具合・明るさ・荒さ | レベル・気合度・エフェクト・技名 |
| テキスト（`features.text_features`） | 「！」の数、「ー」や同じ文字の連続、カタカナの割合 | レベル |
| 動き（`motion.py`） | 手足の速さ・腕の広がり・足の開き | レベル |
| 感情モデル（`emotion.py`、任意） | 興奮度（0〜1） | レベル |

- レベル：声の点（音量・長さ・声の高さ・興奮度・テキストに重みをかけて合計）70％ ＋ 動きの点 30％。動きが測れないときは声だけ。
  - 動きは腰が中心の座標で測るので、ジャンプや走り回る動きは点にならない。
- レベル：合計点 0〜1 を 1〜100 に伸ばす。
- 気合度（Gemini が使えないとき）：言葉の勢い・抑揚・長さ。
- 技名（Gemini が使えないとき）：声の特徴（大小・高低・長短のうち一番目立つもの）＋叫んだ言葉＋エフェクトごとの言葉。言葉の一覧は `words.py`。
- エフェクト：かなり高い声＝`beam`、長い声＝`wave`、それ以外＝`bullet`。
- 声がほとんど入っていない音（雑音・無音）は、レベルと気合度が最低になる。
- 基準値と重みはすべて `criteria.py` にある（【変更ポイント】のところ）。

## 判定基準の調整のしかた
1. 叫び声を録って `server/data/judge_samples/` に置く。ファイル名は `male_xxx.wav` / `female_xxx.wav` / `other_xxx.wav`。叫んだ言葉は同じ名前の `.txt` に書く（無くてもよい）。動きも見るときは motion.json を同じ名前の `.json` で置く。
2. `server/` で `python -m app.judge.analyze` を実行すると、数値の表が出て、同じフォルダに `results.csv` ができる。
3. 表を見て `criteria.py` の値を変え、もう一度実行する。

`data/` は Git に上げない。音声はチームの共有ドライブなどで回す。

## 感情モデル（任意）
`pip install -r app/judge/requirements-emotion.txt` で入る（初回の判定のときに約1.2GBをダウンロードする）。
入っていない、または読み込めないときは自動で省き、音声の数値とテキストだけで判定する。
`$env:JUDGE_USE_EMOTION = "0"` を設定すれば、明示的に切れる。

- モデル：`audeering/wav2vec2-large-robust-12-ft-emotion-msp-dim`（CC BY-NC-SA 4.0、非商用）
- Windows の「スマート アプリ コントロール」が有効な PC では、torch の DLL が止められて使えない。
