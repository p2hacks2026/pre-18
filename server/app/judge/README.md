# judge：声の判定（担当：まっちゃん）

叫び声（wav）と叫んだ言葉から **色**（`#RRGGBB`）と **レベル**（今は仮で 1〜5）を決める。
生成AIは使わない。同じ音声とテキストなら毎回同じ結果になる。

```python
from app import judge
judge.evaluate(audio_path, text, gender)   # {"color": "#F53D00", "level": 5}
```

## 判定の材料
| 材料 | 中身 | 使い道 |
|---|---|---|
| 音声の数値（`features.py`） | 音量・叫んでいる時間・声の高さ（性別ごとの基準からの半音差）・抑揚・明るさ・荒さ | レベル・色 |
| テキスト（`features.text_features`） | 「！」の数、「ー」や同じ文字の連続、カタカナの割合 | レベル |
| 感情モデル（`emotion.py`、任意） | 興奮度・ポジティブさ（0〜1） | レベル・色 |

- レベル：音量・長さ・声の高さ・興奮度・テキストの点数（0〜1）に重みをかけて合計し、段階に分ける。
- 色：声のトーン（高さと明るさ）で色相（低く暗い声は青、高く明るい声は赤オレンジ）、ポジティブさで色相を少しずらす。興奮度で鮮やかさ、音量で明るさを決める。
- 基準値と重みはすべて `criteria.py` にある（【変更ポイント】のところ）。

## 判定基準の調整のしかた
1. 叫び声を録って `server/data/judge_samples/` に置く。ファイル名は `male_xxx.wav` / `female_xxx.wav` / `other_xxx.wav`。叫んだ言葉は同じ名前の `.txt` に書く（無くてもよい）。
2. `server/` で `python -m app.judge.analyze` を実行すると、数値の表が出て、同じフォルダに `results.csv` ができる。
3. 表を見て `criteria.py` の値を変え、もう一度実行する。

`data/` は Git に上げない。音声はチームの共有ドライブなどで回す。

## 感情モデル（任意）
`pip install -r app/judge/requirements-emotion.txt` で入る（初回の判定のときに約1.2GBをダウンロードする）。
入っていない、または読み込めないときは自動で省き、音声の数値とテキストだけで判定する。
`$env:JUDGE_USE_EMOTION = "0"` を設定すれば、明示的に切れる。

- モデル：`audeering/wav2vec2-large-robust-12-ft-emotion-msp-dim`（CC BY-NC-SA 4.0、非商用）
- Windows の「スマート アプリ コントロール」が有効な PC では、torch の DLL が止められて使えない。
