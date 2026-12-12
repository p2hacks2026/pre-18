using UnityEditor;
using UnityEngine;

// 担当：イハ。エディタで、自分の登録（user_id）を消して、キャラを新しく作り直せるようにする。
// 上のメニュー Tools → 「新しくキャラを作る（登録を消す）」。消した後に Play すると、タイトルの後でキャラメイクの画面になる。
// サーバーの前のキャラは消えない（すれちがいの相手として残る）。接続先（ServerUrl）は消さない。
public static class ResetUser
{
    [MenuItem("Tools/新しくキャラを作る（登録を消す）")]
    static void Run()
    {
        var id = PlayerPrefs.GetString("UserId", "");
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("新しくキャラを作る", "Play を止めてから、もう一度押してください。", "OK");
            return;
        }
        if (id == "")
        {
            bool debug = Resources.Load<TextAsset>("DebugUserId") != null;
            EditorUtility.DisplayDialog("新しくキャラを作る", debug
                ? "登録はありません。ただし Resources の DebugUserId.txt が使われています。新しく作るなら、そのファイルを消してください。"
                : "登録はありません。このまま Play すると、キャラメイクから始まります。", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("新しくキャラを作る",
                $"今の登録（user_id: {id}）を、このパソコンの Unity から消します。\nサーバーの前のキャラは消えません。\n消した後に Play すると、キャラメイクから始まります。",
                "消す", "やめる")) return;
        PlayerPrefs.DeleteKey("UserId");
        PlayerPrefs.Save();
        Debug.Log($"[ResetUser] 登録を消しました（前の user_id: {id}）。Play すると、キャラメイクから始まります。");
    }
}
