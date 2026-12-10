# プロジェクト共有ルール（P2ハッカソン：お題「！」）

このファイルはリポジトリ直下に置く。Claude Code は毎回これを読み込む。
**仕様・担当・受け渡し形式を変えるときは、このファイルを PR で更新してからコードを書く。**

## 自分が誰かを Claude に伝える
各自、リポジトリ直下に `CLAUDE.local.md`（Git には上げない）を作り、1行だけ書く：
```
私の担当は「らいと」。
```

## Claude Code への絶対ルール
1. **自分の担当フォルダ以外は編集しない。** 他人の担当範囲に変更が必要なら、コードは書かず「誰に何を頼むか」を報告する。**ただしイハだけは、全員のコードを編集してよい**（全体の調整・統合役）。イハが他人の担当を直したら、PR の説明に「何を直したか」を書き、その担当者に知らせる。
2. **下の担当表にない機能は実装しない。** 見つけたら「未決事項」に追記する PR を出し、チームに確認する。
3. 他人の機能がまだ無いときは、**自分のフォルダ内に仮実装（スタブ）を置いて**進める。他人のフォルダに仮ファイルを作らない。
4. 受け渡し形式（API・JSON・C# の公開関数）はこのファイルに書いた形を守る。変えるときは先にこのファイルを更新する。
5. 作業の最初に `git pull origin main` をする。作業の最後に PR を出すところまでやる（下記 Git ルール）。

## アプリ概要
- 叫び声（アフレコ音声）と動き（動画から姿勢推定）を登録した Mii 風キャラが、叫びながら動く。
- 叫びの内容・音量・声色から AI が **色** と **レベル** を決める（判定基準はまっちゃんが作る）。
- 位置情報をサーバーで照合して「すれちがい」を判定する。**同じ相手とは1日1回**。日付が変われば再びすれちがえる。
- すれちがった人は「広場」に並び、一定間隔で叫び＋モーションを繰り返す（画面に映っている人だけ）。
- すれちがった人を数人連れてダンジョンを攻略する。攻撃は叫び＋モーション、ダメージはレベルで決まる。
- フロント：Unity（Android / iPhone）。バック：Python（FastAPI）。
- ストア公開なし。位置情報は**アプリを開いている間だけ**取る（ネイティブコードは書かない）。

## 担当表
- **フロント** = Unity（C#）、`unity/` 以下。**バック** = Python（FastAPI）、`server/` 以下。**素材** = Blender・3Dモデル。

| 人 | フロント（Unity / C#） | バック（Python） | 素材 |
|---|---|---|---|
| けんじ | すれちがい：位置取得と送信 `Passing/`<br>広場：配置、自キャラ移動、画面内の人だけ叫ばせる制御 `Plaza/` | サーバー土台・DB・ファイル保存 `core/`<br>ユーザー登録API `routers/users.py`<br>すれちがい照合・1日1回の判定・デモ用デバッグAPI `routers/passing.py`<br>発表当日のサーバー環境 | – |
| イハ | Unity土台（バージョン、フォルダ、Git設定、シーン構成、画面遷移）・通信の共通部分 `Common/`<br>キャラメイク画面（名前・性別の選択を含む） `CharacterMake/`<br>全体UI・すれちがい回数画面・デモ用ボタン `UI/` | – （通信の形はけんじと合わせる） | – |
| らいと | 録画・アフレコ・叫んだ言葉のテキスト入力・プレビュー・撮り直し・アップロード `Recording/`<br>キャラにモーションを当てて声と再生する `ShoutPlayer` `Motion/`<br>すれちがい時のあいさつ演出 `Greeting/` | 動画・音声の受け取りAPI `routers/media.py`<br>姿勢推定→アニメ用データ `media/` | – |
| まっちゃん | ダンジョン（進行・戦闘・ダメージ計算） `Dungeon/` | 判定基準の作成・音声解析（音量・声の高さ・声質などの数値）・判定（色とレベル） `judge/` | – |
| るか | 色・レベル表示エフェクト `Art/` | – | Blender キャラ（Humanoid 骨格・着せ替えパーツ）`blender/`<br>**最初に仮モデル1体**<br>広場・ダンジョンの3D素材 `Art/` |

フォルダはフロントなら `unity/Assets/_Project/` 以下、バックなら `server/app/` 以下。

### シーンの担当（シーンは1人だけが編集する）
| シーン | 担当 |
|---|---|
| Title / CharacterMake / PassingList | イハ |
| Recording / Greeting | らいと |
| Plaza | けんじ |
| Dungeon | まっちゃん |

## フォルダ構成
```
/CLAUDE.md
/unity/                     Unity プロジェクト（イハが作成）
  Assets/_Project/<機能名>/   上の担当表どおり
/server/                    FastAPI（けんじが作成）
  app/main.py               ルーター登録のみ（けんじ）
  app/core/                 設定・DB・共通処理（けんじ）
  app/routers/              API（ファイルごとに担当）
  app/media/                姿勢推定など（らいと）
  app/judge/                音声解析・判定（まっちゃん）
/blender/                   元データ（るか）
```

## 受け渡し形式（案：各担当が確定したら更新する）
### ファイル
- 動画：mp4（H.264）、最大10秒。音声：wav（モノラル）、動画の長さ以下。
- 動画と音声は**合成せず別ファイル**で保存。再生時に同時スタートする。

### API（サーバー）
| メソッド・パス | 担当 | 送る | 返す |
|---|---|---|---|
| `POST /users` | けんじ | `name`, `gender`(`male`/`female`/`other`), `avatar`(JSON) | `user_id` |
| `GET /users/{user_id}` | けんじ | – | `name`, `avatar`, `color`, `level` |
| `POST /media/{user_id}` | らいと | `video`(mp4), `audio`(wav), `text`(叫んだ言葉) | `status` |
| `GET /media/{user_id}` | らいと | – | `video_url`, `audio_url`, `motion_url`, `duration` |
| `POST /location` | けんじ | `user_id`, `lat`, `lng`, `timestamp`(Unix 秒) | `{user_ids: [...]}` 新しくすれちがった相手（無ければ `[]`） |
| `GET /passings/{user_id}` | けんじ | – | `{passings: [{user_id, name, count, last_date}]}` |
| `POST /debug/pass` | けんじ | `user_id`, `other_id`(省略でランダム) | `{other_id, created}` |
| `POST /debug/reset-today` | けんじ | `user_id`(省略で全員) | `{deleted}` |

- 一覧は Unity の `JsonUtility` で読めるように `{キー: [...]}` で包んで返す。
- `POST /location` はアプリを開いている間、数十秒ごとに送る（2分送らないと照合対象から外れる）。

### アニメ用データ（`motion_url` が返す JSON）
- サーバー（らいと）は姿勢推定の結果を**関節座標のまま**返す。ボーン回転への変換は Unity 側の `ShoutPlayer`（らいと）で行う。
- 形式：`{"format": "mediapipe33", "fps": 30, "frames": [[[x, y, z], ...33点], ...]}`
  - 座標は MediaPipe の world landmarks（単位 m、腰中心）。点の並びは MediaPipe Pose の 33 点の順。
- 骨格（るか）への対応は Unity 側だけで調整する。Humanoid のボーン名で足りない・座標系が合わない場合は、るかが PR にコメントする。

### サーバー内部の関数
- まっちゃん → らいとが呼ぶ：`judge.evaluate(audio_path: str, text: str, gender: str) -> {"color": "#RRGGBB", "level": int}`
  - `level` は **1〜100**。`color` は 声の高さ→色相、声質（澄み具合）→鮮やかさ、声量→明るさ で決まる。
  - `POST /media` の受信後にらいとが呼び、結果をけんじの DB 関数でユーザーに保存する。
- けんじ → らいとが呼ぶ（`app/core/`）：
  - `db.save_judge_result(user_id: str, color: str, level: int) -> bool`（ユーザーがいなければ `False`）
  - `db.get_user(user_id: str) -> dict | None`（`gender` もここから取れる）
  - `await storage.save_upload(user_id: str, filename: str, upload: UploadFile) -> Path`
  - `storage.file_url(user_id: str, filename: str) -> str`（例：`/files/<user_id>/video.mp4`）

### 声の判定方針
- 判定材料は **音声の数値**（音量・長さ・声の高さと抑揚・声質）＋ **本人が入力したテキスト**。音声認識（文字起こし）は使わない（叫び声は認識精度が低いため）。
- 生成AIは使わない（結果がぶれる・有料のため）。感情認識モデルは余裕があれば「感情の強さ」として追加する程度。
- 声の高さは `gender` ごとの基準で判定する。`other` は男女を合わせた平均を基準にする。
- 性別だけでは個人差を吸収しきれない。精度を上げたい場合は、登録時に「普段の声で一言」録ってその人の基準にする方法がある（工程が増えるため今回は性別のみ）。
- 性別の選択画面には「声の判定に使います」と一言添える（イハ）。

### Unity の公開機能
- `UserSession.UserId`（イハ）：自分のユーザーID。どこからでも参照できる。
- `ApiClient`（イハ）：サーバー通信の共通部分。各自はこれを通して通信する。
- `ShoutPlayer.Play(string userId, Action onComplete)`（らいと）：そのユーザーのキャラが叫び＋モーションを再生する。広場・あいさつ・ダンジョンはこれを呼ぶだけ。
- `ShoutCharacter`（らいと）：叫ばせたいキャラ（Humanoid・Tポーズ・+Z 向き）に付けるコンポーネント。`userId` を入れると、`ShoutPlayer.Play` でそのキャラが動く（付けていないと声だけ）。
- `Passing.PassingSender.OnPassed`（けんじ）：`static event Action<string[]>`。新しくすれちがった相手の user_id が届くと呼ばれる。あいさつ演出（らいと）はこれを購読する。`PassingSender` はアプリ起動時に自動で動くので、シーンに置かなくてよい。
- キャラモデル（るか）：FBX、Humanoid 骨格、Tポーズ、1単位=1m。

## Git ルール
- `main` に直接 push しない。ブランチ名：`<名前>/<機能>`（例：`rai/recording`）。
- 作業前に `git pull origin main`、PR 前にもう一度 `main` を取り込んで衝突を解消する。
- PR は小さく。説明に「何を作ったか」「他の人に影響するか」を書く。受け渡し形式に関わる変更は関係者に知らせる。
- Unity の `.meta` ファイルは必ず一緒にコミットする。`Library/` `Temp/` `Build/` は上げない。
- 動画・音声・モデル・画像は Git LFS。`.env` や鍵は絶対に上げない。

## サーバー環境（けんじ）
- けんじの PC で FastAPI を動かし、**ngrok** で https の固定 URL を付けて公開する。会場の Wi-Fi に関係なくつながり、https なので Unity で HTTP 許可の設定は要らない。
- **URL はリポジトリに書かない**（リポジトリは公開されている）。けんじがチームのチャットで共有する。
- Unity の通信には、ngrok の警告ページで止められないようにヘッダー `ngrok-skip-browser-warning: true` を付ける（`ApiClient`：イハ）。
- けんじの PC が起動していて、サーバーと ngrok が動いている間だけつながる。つながらないときはけんじに連絡する。
- Python は **3.10 以上**（DB で SQLite の `RETURNING` を使うため）。本番はけんじの PC の 3.15。
- 動作確認済み（らいと、2026-12-10）：Python 3.15.2 / mediapipe 1.3.0 / opencv-python 5.1.0。姿勢推定は mediapipe の `PoseLandmarker`（Tasks API）を使う（古い `mp.solutions` は 1.x で無くなった）。初回は `.task` モデルファイルのダウンロードが必要。
- Unity は **6000.6.12f1**（Unity 6、URP 17.6.0、Input System 1.20.1）。全員この版で開く（`unity/ProjectSettings/ProjectVersion.txt`）。
- 初めての PC での準備（venv・ngrok のインストール）は `server/README.md`。

### 起動手順（毎回）
PowerShell の窓を2つ開き、**同じ PC で**両方動かす。
```powershell
# 窓1：サーバー
cd <リポジトリ>\server
.venv\Scripts\python -m uvicorn app.main:app --host 0.0.0.0 --port 8000
# 窓2：公開（固定ドメインはチャットで共有したもの）
ngrok http --url=<固定ドメイン> 8000
```
- 窓1に `Uvicorn running on http://0.0.0.0:8000`、窓2に `Session Status  online` と出れば起動完了。
- 確認：スマホかブラウザで `https://<固定ドメイン>/health` を開き、`{"status":"ok"}` が出れば OK。
- 止めるときは各窓で `Ctrl + C`。
- pull して `requirements.txt` が変わっていたら、起動前に `.venv\Scripts\python -m pip install -r requirements.txt`。

### 注意事項
- **窓は2つとも開いたままにする**。閉じる・PC がスリープすると止まり、スマホには `ERR_NGROK_3200`（endpoint is offline）が出る。使う間はスリープしない設定にする。
- **窓1と窓2は同じ PC で動かす**（ngrok はその PC の 8000 番を公開する仕組み）。
- **別の PC で動かす場合**
  - その PC で `server/README.md` の初回準備をする。
  - 固定 URL はけんじの ngrok アカウントに付いているので、けんじの authtoken を登録する（別アカウントだと URL が変わり、Unity の接続先も変わる）。authtoken はパスワードと同じ扱いで、Git やチャットに載せない。
  - 無料プランでは同じ URL を2台で同時に公開できない。切り替えるときは前の PC の ngrok を止める。
  - **データ（ユーザー・すれちがい記録・動画・音声）は PC ごとに別**（`server/data/`）。続けて使うなら `server/data/` をフォルダごとコピーする。
- 基本はけんじの PC に固定し、他の PC は予備にする。
- `server/data/app.db` を消すと全員のユーザーが消える。

## デモ用（発表当日の対策）
- 屋内は GPS の誤差が大きい：判定半径は設定で変えられるようにする（けんじ）。
- 「すれちがった扱いにする」「1日1回の制限を解除する」デバッグ機能：サーバー側けんじ、ボタンはイハ。
- iPhone は無料 Apple ID だと7日で起動できなくなる。発表直前に入れ直す。

## 未決事項（決まったら担当表へ移す）
- 叫びの判定基準の中身 — まっちゃん