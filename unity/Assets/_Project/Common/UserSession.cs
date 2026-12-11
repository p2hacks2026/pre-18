using UnityEngine;

// 担当：イハ（仮実装：らいと）。自分の user_id と接続先を、どこからでも読めるようにする。
// shortcut: 端末の PlayerPrefs に覚えるだけ。ApiClient ができたら接続先はそちらへ移す
public static class UserSession
{
    // 登録前なら ""。開発中は Resources の DebugUserId.txt（Git に上げない）も使える
    public static string UserId => Read("UserId", "DebugUserId");

    // 画面で入れた接続先。初回は Resources の ServerUrl.txt（Git に上げない）
    public static string ServerUrl => Read("ServerUrl", "ServerUrl").TrimEnd('/');

    public static void SaveUserId(string id) => Save("UserId", id);
    public static void SaveServerUrl(string url) => Save("ServerUrl", url.Trim());
    public static void ClearUserId() => PlayerPrefs.DeleteKey("UserId");

    static void Save(string key, string value)
    {
        PlayerPrefs.SetString(key, value);
        PlayerPrefs.Save();
    }

    static string Read(string key, string resource)
    {
        var saved = PlayerPrefs.GetString(key, "");
        if (saved != "") return saved;
        var asset = Resources.Load<TextAsset>(resource);
        return asset == null ? "" : asset.text.Trim();
    }
}
