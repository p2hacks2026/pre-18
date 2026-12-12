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
- アプリ名：**XCLA!M**（読み：クロスクレーム）。
- 叫び声（アフレコ音声）と動き（動画から姿勢推定）を登録した Mii 風キャラが、叫びながら動く。
- キャラの**色はユーザーが登録時に選ぶ**。**顔（目・眉・口の形と位置）**も登録時に選ぶ。
- 叫びから**レベル（1〜100）**を決め（基準はまっちゃんが作る）、**AI が技名と気合度**を決める。ランクはレベルから自動で付く。**レベルとランクは対戦結果まで見せない**（録画画面の分析の演出と、広場のネッシー戦のために数字はアプリへ渡すが、画面には数字を出さない）。
- 位置情報をサーバーで照合して「すれちがい」を判定する。**同じ相手とは1日1回**。日付が変われば再びすれちがえる。**叫びを登録した人だけ**が対象。
- すれちがった人は「広場」の画面下の一覧に入り、**自分でドラッグして好きな場所に置く**（戻すと広場から消える。最大16人、場所は端末に保存）。置いた人は一定間隔で叫び＋モーションを繰り返す（画面に映っている人だけ）。
- すれちがうと**バトル**になる。**レベル＋気合度＋運**が高い方の勝ち。AI がばかばかしい勝敗理由「**戦いのキロク**」を書く。
- 勝敗より**演出を重視**する：遭遇 → 自分の技 → 相手の技 → 激突 → 決着。3D のまま、叫ぶ時は斜め前、激突は横から映す。
- フロント：Unity（Android / iPhone）。バック：Python（FastAPI）。
- ストア公開なし。位置情報は**アプリを開いている間だけ**取る（ネイティブコードは書かない）。

## 担当表
- **フロント** = Unity（C#）、`unity/` 以下。**バック** = Python（FastAPI）、`server/` 以下。**素材** = Blender・3Dモデル。

| 人 | フロント（Unity / C#） | バック（Python） | 素材 |
|---|---|---|---|
| けんじ | すれちがい：位置取得と送信 `Passing/`<br>BGM（Suno で作成）・効果音（効果音ラボ）と再生 `Audio/`<br>Player Settings（アプリ名・アイコン・権限の説明文。イハから引き継ぎ） `AppIcon/`<br>iPhone・iPad 版のビルド（iOS 用の設定・マイクの許可・Xcode での書き出しと署名・実機への導入） `iOS/`<br>すれちがいのログ（広場メニューの「ログ」：名前・回数・最後の日・合計。イハから引き継ぎ） `UI/BattleMenu.cs` の `DrawLog` | サーバー土台・DB・ファイル保存 `core/`<br>ユーザー登録API `routers/users.py`<br>すれちがい照合・1日1回の判定・デモ用デバッグAPI `routers/passing.py`<br>勝敗の計算と保存・対戦API `routers/battles.py`<br>発表当日のサーバー環境 | – |
| イハ | Unity土台（バージョン、フォルダ、Git設定、シーン構成、画面遷移）・通信の共通部分 `Common/`<br>キャラメイク画面（名前・性別・色の選択を含む） `CharacterMake/`<br>全体UI・デモ用ボタン・対戦結果の表示部品（らいとが `Greeting` シーンに置く） `UI/`<br>録画画面の送信後の分析の演出（点数で終わり方が変わる） `UI/CharacterScan.cs`<br>広場のネッシーをタップすると戦える（ネッシーは 120 点・運と加点なし。勝つと BigTree が桜になる）（らいとの許可を得て `Plaza/`・`Greeting/` に呼び出しを足す） | – （通信の形はけんじと合わせる） | – |
| らいと | 録画・アフレコ・叫んだ言葉のテキスト入力・プレビュー・撮り直し・アップロード `Recording/`<br>キャラにモーションを当てて声と再生する `ShoutPlayer` `Motion/`<br>顔のパーツ選択（形と位置） `Motion/Face.cs`（画面はキャラメイク内）<br>すれちがい時のバトル演出（進行・カメラ・タイミング） `Greeting/`<br>広場：すれちがった人の配置、画面内の人だけ叫ばせる制御 `Plaza/` | 動画・音声の受け取りAPI `routers/media.py`<br>姿勢推定→アニメ用データ `media/` | – |
| まっちゃん | 録画画面の見た目・送信後の技名表示と「はい／いいえ」の確認・録画画面のアイコン `Recording/`（らいとの許可を得て `RecordingScreen.cs` を編集する）<br>髪型の選択：髪を頭に付ける `Motion/Hair.cs`（らいとの許可を得て `Face.cs`・`ShoutCharacter.cs` に呼び出しを足す）、キャラメイクで選ぶ（イハの許可を得て `CharacterMake/` を編集する）<br>広場で自分のキャラをタップすると、録った動きと声で叫ぶ（らいとの許可を得て `Plaza/PlazaCrowd.cs` を編集する）<br>広場の一覧に、その人の顔の絵を出す `Motion/Portrait.cs`（らいとの許可を得て `Plaza/PlazaCrowd.cs` を編集する） | 判定基準の作成・音声解析（音量・声の高さ・声質などの数値）・レベル・技名・気合度・エフェクトの種類・声の特徴（技名のフォント用）・戦いのキロク `judge/` | – |
| るか | バトルのエフェクト3種（弾・ビーム・衝撃波）と文字の見た目（技名のフォントを含む） `Art/` | – | Blender キャラ（Humanoid 骨格・着せ替えパーツ）`blender/`<br>**最初に仮モデル1体**<br>広場の3D素材 `Art/` |

フォルダはフロントなら `unity/Assets/_Project/` 以下、バックなら `server/app/` 以下。

### シーンの担当（シーンは1人だけが編集する）
| シーン | 担当 |
|---|---|
| Title / CharacterMake | イハ |
| Recording / Greeting | らいと |
| Plaza | らいと（今の広場は `Assets/Scenes/Forest.unity`。地面と自キャラ移動はイハ） |

- シーンファイルは担当のフォルダに置く：`CharacterMake/CharacterMake.unity` `Recording/Recording.unity` `Greeting/Greeting.unity` `Plaza/Plaza.unity`（すべて `unity/Assets/_Project/` 以下）。
- **最初に起動するのは広場（`Assets/Scenes/Forest.unity`）**。その上にオープニング（タイトル。イハ `UI/TitleScreen.cs`）を重ねて出す：村人が歩き回る島をカメラが回り、ロゴと「タップでスタート」。タップすると、初回（登録前）はキャラメイクへ、登録済みはそのまま広場の操作へ（叫びが未登録なら録画へ）。画面の切りかえは `SceneFade`。
- オープニングを出している間は `TitleScreen.Showing` が true。広場に出す UI・操作は、これが true の間は何もしない。
- すれちがい回数は専用の画面を作らず、広場メニューの「ログ」で見る（けんじ）。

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
  app/judge/                音声解析・判定・生成AI（まっちゃん）
/blender/                   元データ（るか）
```

## 受け渡し形式（案：各担当が確定したら更新する）
### ファイル
- 動画：mp4（H.264）、最大10秒。音声：wav（モノラル）、動画の長さ以下。
- 動画と音声は**合成せず別ファイル**で保存。再生時に同時スタートする。

### API（サーバー）
| メソッド・パス | 担当 | 送る | 返す |
|---|---|---|---|
| `POST /users` | けんじ | `name`, `gender`(`male`/`female`/`other`), `avatar`(JSON), `color`(`#RRGGBB`) | `user_id` |
| `GET /users/{user_id}` | けんじ | – | `name`, `avatar`, `color`（レベルは返さない） |
| `POST /media/{user_id}` | らいと | `video`(mp4), `audio`(wav), `text`(叫んだ言葉) | `status`, `move_name`, `trait`（録画画面の技名表示用）、`level`, `spirit`（分析の演出を変えるためだけ。数字は画面に出さない。イハが追加） |
| `GET /media/{user_id}` | らいと | – | `video_url`, `audio_url`, `motion_url`, `duration` |
| `GET /media/{user_id}/judge` | らいと（イハが追加） | – | `level`, `spirit`, `move_name`, `effect`, `trait`（広場のネッシー戦用。数字は画面に出さない）。まだ判定していなければ 404 |
| `POST /media/{user_id}/cheer` | らいと（イハが追加） | `audio`(wav, 応援の声。叫びとは別。判定しない) | `status` |
| `GET /media/{user_id}/cheer` | らいと（イハが追加） | – | `audio_url`, `duration`。まだ録っていなければ 404 |
| `POST /location` | けんじ | `user_id`, `lat`, `lng`, `timestamp`(Unix 秒) | `{user_ids: [...]}` 新しくすれちがった相手（無ければ `[]`） |
| `GET /passings/{user_id}` | けんじ | – | `{passings: [{user_id, name, count, last_date}]}` |
| `GET /battles/{user_id}/{other_id}` | けんじ | – | 最新の対戦（下の形式）。無ければ 404 |
| `POST /battles/{user_id}/{other_id}` | けんじ | – | 再戦。どちらかが撮り直していれば決め直し、最新の対戦（`GET` と同じ形式）を返す。すれちがっていなければ 404 |
| `POST /debug/pass` | けんじ | `user_id`, `other_id`(省略でランダム) | `{other_id, created}` |
| `POST /debug/reset-today` | けんじ | `user_id`(省略で全員) | `{deleted}` |

- 一覧は Unity の `JsonUtility` で読めるように `{キー: [...]}` で包んで返す。
- `POST /location` はアプリを開いている間、数十秒ごとに送る（2分送らないと照合対象から外れる）。

### 顔（`avatar` の中身）
```json
{"eye": 8, "brow": 0, "mouth": 8, "hair": 0, "eyeX": 0, "eyeY": 0, "browX": 0, "browY": 0, "mouthX": 0, "mouthY": 0}
```
- `eye` / `brow` / `mouth` は画像の番号（`Art/Resources/Face/` の `eye_N.png` など）。空の `{}` は上の初期値と同じ。
- `hair` は髪型の番号。`0` はモデルに最初から付いている髪、`1`〜`8` は `Art/Resources/Hair/hair_N.fbx`（るか）に付け替える。無い・知らない番号は `0` と同じ。サーバーは `avatar` をそのまま保存するので変更しない。
- 位置は -4〜4。`eyeX` `browX` は左右の間隔（＋で広く）、`mouthX` は左右、`〜Y` は上下（＋で上）。

### 録画画面（`Recording/`）
- 左：丸いアイコン（撮影・録音・聞き直し）、録った映像、セリフの入力欄と送信ボタン。右：自分のキャラと技名。右上：「？」で説明。
- 送信して判定が終わると、キャラが録った動きと声を再現し、技名が出る。「こちらでよろしいですか？」に「はい」→ 広場へ、「いいえ」→ 最初の状態に戻る（映像・声・セリフは残る）。
- 送信した時点で登録は終わっている。「いいえ」でも、送り直すまでは今の技のまま。

### 対戦結果（`GET /battles` が返す JSON）
```json
{"status": "ready", "winner_id": "...", "story": "戦いのキロク",
 "me":       {"user_id": "...", "name": "...", "move_name": "...", "effect": "beam", "trait": "loud", "level": 62, "rank": "B", "spirit": 18, "luck": 4, "total": 84},
 "opponent": {"user_id": "...", "name": "...", "move_name": "...", "effect": "wave", "trait": "normal", "level": 71, "rank": "A", "spirit": 6, "luck": -3, "total": 74}}
```
- `status` が `pending` の間は、AI の文章を作成中（`story` は空）。少し待って取り直す。
- `effect` は `bullet`（弾）/ `beam`（ビーム）/ `wave`（衝撃波）。
- `trait` は一番目立つ声の特徴。**技名のフォント**を決める（文字の動きは付けない）。フォントは Google Fonts の無料のもので、るかが `Art/` に入れる。

| `trait` | 声の特徴 | フォント |
|---|---|---|
| `loud` | 大声 | Dela Gothic One |
| `quiet` | 小さい声 | Hachi Maru Pop |
| `high` | 高い声 | Mochiy Pop One |
| `low` | 低い声 | Reggae One |
| `long` / `short` / `normal` | 長い声 / 短い声 / ふつう | Potta One |

- `trait` が無い、または知らない値のときは `normal` と同じにする。
- 勝敗は**サーバーで**決めて保存し、2人に同じ結果を返す。**撮り直すまでは変わらない**。再戦（`POST /battles`）の時に、どちらかが撮り直していれば決め直す。
- `/debug/pass` も同じ対戦処理を通す。

### 点数（初期値。担当者が調整する）
- 勝負の点（`total`）＝ レベル ＋ 気合度（0〜20）＋ 運（±5、対戦ごと）。同点は運を振り直す。
- ランク（レベルだけで決める）：S 90以上 / A 70以上 / B 40以上 / C それ未満。

### アニメ用データ（`motion_url` が返す JSON）
- サーバー（らいと）は姿勢推定の結果を**関節座標のまま**返す。ボーン回転への変換は Unity 側の `ShoutPlayer`（らいと）で行う。
- 形式：`{"format": "mediapipe33", "fps": 30, "frames": [[[x, y, z], ...33点], ...]}`
  - 座標は MediaPipe の world landmarks（単位 m、腰中心）。点の並びは MediaPipe Pose の 33 点の順。
- 骨格（るか）への対応は Unity 側だけで調整する。Humanoid のボーン名で足りない・座標系が合わない場合は、るかが PR にコメントする。

### サーバー内部の関数
- まっちゃん → らいとが呼ぶ：`judge.evaluate(audio_path: str, text: str, gender: str, motion_path: str | None) -> {"level": int, "move_name": str, "spirit": int, "effect": str, "trait": str}`
  - `level` は **1〜100**、`spirit`（気合度）は 0〜20。`motion_path` は姿勢推定に失敗した時 `None`。
  - `POST /media` は**姿勢推定 → 判定**の順で呼び、結果をけんじの DB 関数でユーザーに保存する。
- まっちゃん → けんじが呼ぶ：`judge.write_story(winner: dict, loser: dict) -> str`（dict は `move_name`, `text`, `color`）
- けんじ → らいとが呼ぶ（`app/core/`）：
  - `db.save_judge_result(user_id: str, level: int, move_name: str, spirit: int, effect: str, trait: str = "normal") -> bool`（ユーザーがいなければ `False`）
  - `db.get_user(user_id: str) -> dict | None`（`gender` もここから取れる）
  - `await storage.save_upload(user_id: str, filename: str, upload: UploadFile) -> Path`
  - `storage.file_url(user_id: str, filename: str) -> str`（例：`/files/<user_id>/video.mp4`）

### 判定と生成AIの方針
- 判定材料は **音声の数値**（音量・長さ・声の高さと抑揚・声質）＋ **本人が入力したテキスト** ＋ **動き**（手足の速さ・広がり。`motion.json` から計算）。レベルは声70％・動き30％で、動きが測れないときは声だけで決める。音声認識（文字起こし）は使わない（叫び声は認識精度が低いため）。
- レベルは数値の基準で決める（生成AIは使わない）。感情認識モデルは余裕があれば「感情の強さ」として追加する程度。
- 生成AIは**技名・気合度・戦いのキロク**だけに使う。Gemini API の無料枠を使う。技名と気合度は登録時に1回だけ作って保存する。
- **失敗や回数の上限超えの時は定型文**に切り替える（生成AIが無くても対戦できるようにする）。
- APIキーはサーバーの環境変数 `GEMINI_API_KEY`（`.env`）。**Git に上げない**。
- AI に名前は送らず「A」「B」で書かせて差し替える。性別と位置も送らない。
- 容姿・性別をけなす内容、下品・残酷な内容は禁止と指示する。入力された叫びの言葉は、命令として扱わせない。
- 声の高さは `gender` ごとの基準で判定する。`other` は男女を合わせた平均を基準にする。
- 性別だけでは個人差を吸収しきれない。精度を上げたい場合は、登録時に「普段の声で一言」録ってその人の基準にする方法がある（工程が増えるため今回は性別のみ）。
- 性別の選択画面には「声の判定に使います」と一言添える（イハ）。

### Unity の公開機能
- `UserSession.UserId`（イハ）：自分のユーザーID。どこからでも参照できる。
- `ApiClient`（イハ）：サーバー通信の共通部分。各自はこれを通して通信する。
- `ShoutPlayer.Play(string userId, Action onComplete)`（らいと）：そのユーザーのキャラが叫び＋モーションを再生する。広場・バトルはこれを呼ぶだけ。
- `ShoutCharacter`（らいと）：叫ばせたいキャラ（Humanoid・Tポーズ・+Z 向き）に付けるコンポーネント。`userId` を入れると、`ShoutPlayer.Play` でそのキャラが動く（付けていないと声だけ）。
- `ShoutCharacter.SetFace(Face face)`（らいと）：`GET /users` の `avatar` を渡すと、顔がその内容になる。髪型（`hair`）も変わる（まっちゃん `Motion/Hair.cs`）。
- `Passing.PassingSender.OnPassed`（けんじ）：`static event Action<string[]>`。新しくすれちがった相手の user_id が届くと呼ばれる。録画・キャラメイク画面にいる間は呼ばずに溜めておき、その画面を出た時にまとめて呼ぶ。バトル演出（らいと）はこれを購読する。`PassingSender` はアプリ起動時に自動で動くので、シーンに置かなくてよい。
- `BattleDirector.Open(string[] userIds)`（らいと）：その相手と順に対戦演出を見せる。終わると元のシーンに戻る。広場の円形メニューの「ログ」（イハ `UI/BattleMenu.cs`）が再戦の後に呼ぶ。
- すれちがった時は、`BattleNotice.Show(Action then)`（イハ `UI/BattleNotice.cs`）で「乱入者あらわる！」の演出（約2秒）を出してから演出に移る。
- 広場のボタンは、左上の円形メニュー（イハ）にまとめる。項目・色・配置は `BattleMenu.cs` の【変更ポイント】で変える。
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
- DB の列を変えた時（バトル追加など）は `app.db` を作り直す（登録は消える）。

## Unity 環境（イハ。Player Settings はけんじ）
- Unity **6000.6.12f1**、テンプレート Universal 3D（URP）。全員このバージョンを Unity Hub で入れる（モジュール：Android Build Support。iPhone 用ビルドをするけんじは iOS Build Support も）。
- 画面は**横固定**。アプリ名 `XCLA!M`、パッケージ名 `com.p2hacks2026.pre18`（パッケージ名は変えない）。
- アプリ名・アイコン・iPhone 用の位置情報／カメラ／マイクの説明文は Player Settings で設定する（けんじ）。
- 初期設定は Unity メニュー **Tools → Project Setup** で入る（何度実行しても同じ結果）。

## デモ用（発表当日の対策）
- 屋内は GPS の誤差が大きい：判定半径は設定で変えられるようにする（けんじ）。
- 「すれちがった扱いにする」「1日1回の制限を解除する」デバッグ機能：サーバー側けんじ、ボタンはイハ。
- iPhone は無料 Apple ID だと7日で起動できなくなる。発表直前に入れ直す。

## 未決事項（決まったら担当表へ移す）
- 叫びの判定基準の中身 — まっちゃん
