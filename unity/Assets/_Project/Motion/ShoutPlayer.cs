using System;
using UnityEngine;

// 担当：らいと。広場・あいさつ・ダンジョンはここの Play を呼ぶだけ。
public static class ShoutPlayer
{
    // shortcut: スタブ。ログを出してすぐ onComplete を呼ぶだけ。
    // 本実装（音声取得・モーション再生・同時スタート）に置き換える。シグネチャは変えない。
    public static void Play(string userId, Action onComplete)
    {
        Debug.Log($"[ShoutPlayer] stub: {userId}");
        onComplete?.Invoke();
    }
}
