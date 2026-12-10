"""技名・気合度・エフェクトの種類・戦いのキロク（担当：まっちゃん）

今はすべて定型文と音声の数値だけで決める。あとで Gemini を足すが、失敗や上限超えの時は
このファイルの定型文に戻るので、ここの関数は例外を出さないようにしておく。
"""

from __future__ import annotations

import hashlib
import random
import unicodedata

from . import criteria as C

EFFECTS = ("bullet", "beam", "wave")  # 弾 / ビーム / 衝撃波

# 技名 = 声の特徴を表す言葉 + 叫んだ言葉 + エフェクトごとの終わりの言葉（例：「無限のうおおお波」）
_PREFIXES = {
    "loud": ("爆裂", "轟く", "大音量の", "窓をゆらす"),
    "quiet": ("ひそやかな", "寝起きの", "内緒の", "図書館の"),
    "high": ("天空の", "つんざく", "宇宙まで届く", "はじける"),
    "low": ("地底の", "魔王の", "どっしり", "腹の底からの"),
    "long": ("終わらない", "無限の", "息の続くかぎりの", "果てなき"),
    "short": ("一瞬の", "せっかちな", "電光石火の", "出会いがしらの"),
    "normal": ("正統派", "まっすぐな", "王道の", "お手本のような"),  # 目立つ特徴が無い時
}
_SUFFIXES = {
    "bullet": ("弾", "バズーカ", "つぶて"),
    "beam": ("ビーム", "光線", "フラッシュ"),
    "wave": ("波", "インパクト", "ウェーブ"),
}
_NO_TEXT = "さけび"  # 叫んだ言葉が入力されていない時
_NO_MOVE = "名もなき技"  # 技名が保存されていない時

# 戦いのキロク = ぶつかり合い + まさかの出来事 + 決着。どの組み合わせでも読めるように書く。
# {A}＝勝った人、{B}＝負けた人（名前は呼ぶ側が差し替える）。{a}＝勝った人の技名、{b}＝負けた人の技名
_CLASHES = (
    "{A}の「{a}」と{B}の「{b}」が、真正面から激突！",
    "{B}の「{b}」に、{A}は「{a}」で真っ向勝負！",
    "先に動いたのは{B}。「{b}」に、{A}も「{a}」で応える！",
    "{A}の「{a}」が町じゅうに響き、{B}の「{b}」がそれを追いかける！",
    "「{a}」対「{b}」。{A}と{B}の、のどをかけた戦いが始まった。",
    "{A}が「{a}」を放てば、{B}も「{b}」で返す！",
    "{B}は「{b}」に今週の元気をすべて込め、{A}は「{a}」に来週の分まで込めた。",
    "目が合った瞬間、{A}の「{a}」と{B}の「{b}」が同時に飛び出した！",
    "{A}の「{a}」に、{B}の「{b}」が待ったをかける！",
    "{B}の「{b}」で空気が震え、{A}の「{a}」で地面まで震えた。",
)
_EVENTS = (
    "そのとき、{B}のくつひもがほどけた。",
    "ところが、{B}の声が途中で裏返ってしまった。",
    "すると、近所の犬がなぜか{A}に加勢した。",
    "その音で、ハトの群れが{B}の頭の上に集まってきた。",
    "すると、通りすがりのおばあちゃんが{A}に拍手を送った。",
    "ところが、{B}は急にのどが渇いてしまった。",
    "そのとき、{B}のおなかが技より大きな音で鳴った。",
    "すると、遠くの山から{A}の声だけが2回返ってきた。",
    "ところが、{B}は{A}の迫力に思わず聞き入ってしまった。",
    "そのとき、{B}は家のカギを閉めたか気になり始めた。",
)
_ENDINGS = (
    "こうして{A}が勝利をもぎ取った。",
    "{A}はドヤ顔のまま勝利した。",
    "審判はいなかったが、誰が見ても{A}の勝ちだった。",
    "勝った{A}は、しばらく声がかれていた。",
    "これが決め手となり{A}の勝ち。{B}は次の練習を誓った。",
    "{A}の勝利である。なお、賞品は特にない。",
    "勝者、{A}。この一戦は町内で三日ほど語り継がれた。",
    "{A}、堂々の勝利。{B}も負けたのに少しうれしそうだった。",
    "勝ったのは{A}。理由を聞かれても、{A}にもよくわからない。",
    "{B}は「今日はこのへんにしておく」と言い残し、{A}の勝ちとなった。",
)


def _clean(text: str | None, limit: int) -> str:
    """改行・制御文字・記号の「」{} を取り、長さを切りそろえる。"""
    chars = (c for c in (text or "") if unicodedata.category(c)[0] != "C" and c not in "「」{}")
    return "".join("".join(chars).split())[:limit]


def effect(feat: dict) -> str:
    """エフェクトの種類。かなり高い声＝ビーム、長い声＝衝撃波、それ以外＝弾。"""
    if feat["pitch_st"] is not None and feat["pitch_st"] >= C.EFFECT_BEAM_PITCH_ST:
        return "beam"
    if feat["duration_sec"] >= C.EFFECT_WAVE_SEC:
        return "wave"
    return "bullet"


def spirit(s: dict) -> int:
    """気合度 0〜SPIRIT_MAX。s は scoring.scores() の点数（0〜1）。"""
    total = sum(w * s[k] for k, w in C.SPIRIT_WEIGHTS.items()) / sum(C.SPIRIT_WEIGHTS.values())
    total *= s["voice"]  # 雑音だけなら 0
    return round(total * C.SPIRIT_MAX)


def trait(feat: dict, s: dict) -> str:
    """一番目立つ声の特徴（_PREFIXES のキー）。点数が真ん中（0.5）から一番離れているものを選ぶ。"""
    pairs = [("loudness", "loud", "quiet"), ("duration", "long", "short")]
    if feat["pitch_st"] is not None:  # 声の高さが取れない（ささやきなど）ときは高さを比べない
        pairs.insert(0, ("pitch_height", "high", "low"))
    key, over, under = max(pairs, key=lambda p: abs(s[p[0]] - 0.5))
    if abs(s[key] - 0.5) < C.MOVE_TRAIT_MIN:
        return "normal"
    return over if s[key] > 0.5 else under


def move_name(text: str | None, effect_type: str, trait_type: str, feat: dict) -> str:
    """技名。同じ録音と言葉なら毎回同じ。録音が違えば、同じ言葉でも候補の中で変わる。"""
    raw = _clean(text, 1000)
    word = raw.rstrip("！!？?。、.,")[: C.MOVE_WORD_MAX] or _NO_TEXT
    seed = f"{raw}/{feat['duration_sec']:.2f}/{feat['loudness_db']:.2f}"
    h = hashlib.sha256(seed.encode("utf-8", "replace")).digest()
    prefixes, suffixes = _PREFIXES[trait_type], _SUFFIXES[effect_type]
    return prefixes[h[0] % len(prefixes)] + word + suffixes[h[1] % len(suffixes)]


def write_story(winner: dict, loser: dict) -> str:
    """戦いのキロク。{A}（勝った人）と {B}（負けた人）は名前に差し替えずにそのまま残す。"""
    a = _clean(winner.get("move_name"), 40) or _NO_MOVE
    b = _clean(loser.get("move_name"), 40) or _NO_MOVE
    story = random.choice(_CLASHES) + random.choice(_EVENTS) + random.choice(_ENDINGS)
    return story.replace("{a}", a).replace("{b}", b)
