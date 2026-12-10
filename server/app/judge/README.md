# judge：声の判定（担当：まっちゃん）

叫び声（wav）と叫んだ言葉から **レベル**（1〜100）・**技名**・**気合度**（0〜20）・**エフェクトの種類** を決め、対戦の **戦いのキロク** を書く。
今は生成AIを使わず、技名・気合度・キロクは定型文と数値で決めている（`words.py`）。あとで Gemini を足す。
色はユーザーが選ぶ仕様に変わったので、`media.py` が新しい形になったら消す。

```python
from app import judge
judge.evaluate(audio_path, text, gender, motion_path)
# {"level": 63, "move_name": "無限のうおおお波", "spirit": 12, "effect": "wave", "color": "#DC4992"}

story = judge.write_story(winner, loser)   # dict は move_name, text, color
story.replace("{A}", 勝った人の名前).replace("{B}", 負けた人の名前)
```

## 判定の材料
| 材料 | 中身 | 使い道 |
|---|---|---|
| 音声の数値（`features.py`） | 音量・叫んでいる時間・声の高さ（性別ごとの基準からの半音差）・抑揚・澄み具合・明るさ・荒さ | レベル・色 |
| テキスト（`features.text_features`） | 「！」の数、「ー」や同じ文字の連続、カタカナの割合 | レベル |
| 感情モデル（`emotion.py`、任意） | 興奮度（0〜1） | レベル |

- レベル：音量・長さ・声の高さ・興奮度・テキストの点数（0〜1）に重みをかけて合計する。
- レベル：合計点 0〜1 を 1〜100 に伸ばす。
- 気合度：言葉の勢い・抑揚・長さ。
- 技名：声の特徴（大小・高低・長短のうち一番目立つもの）＋叫んだ言葉＋エフェクトごとの言葉。言葉の一覧は `words.py`。
- エフェクト：かなり高い声＝`beam`、長い声＝`wave`、それ以外＝`bullet`。
- 色（HSV）：
  - 声の高さ → 色相：普段の声より低い＝青 → 中くらい＝緑 → 高い＝黄 → とても高い＝ピンク
  - 声質（澄み具合）→ 鮮やかさ：ささやき・ハスキー＝くすんだ色（グレー・ベージュ寄り）⇔ 芯のある声＝鮮やか
  - 声量 → 明るさ：小さい＝暗い ⇔ 大きい＝明るい
  - 音の長さは1つの色では表せないので色には使わない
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
