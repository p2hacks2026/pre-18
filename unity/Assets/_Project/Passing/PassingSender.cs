using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace Passing
{
    /// <summary>
    /// すれちがい：アプリを開いている間、位置を取って POST /location に送る（担当：けんじ）。
    /// アプリ起動時に自動で作られ、シーンが変わっても動き続ける（シーンに置かなくてよい）。
    /// </summary>
    public class PassingSender : MonoBehaviour
    {
        /// <summary>新しくすれちがった相手の user_id が届いたら呼ばれる。あいさつ演出（らいと）はこれを購読する。</summary>
        public static event Action<string[]> OnPassed;

        // サーバーは 120 秒送らない人を照合から外すので、それより十分短くする
        const float IntervalSec = 30f;

        [Serializable] class LocationRequest { public string user_id; public double lat; public double lng; public double timestamp; }
        [Serializable] class LocationResponse { public string[] user_ids; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject(nameof(PassingSender));
            DontDestroyOnLoad(go);
            go.AddComponent<PassingSender>();
        }

        IEnumerator Start()
        {
            // shortcut: URL とユーザーIDは Resources の txt（Git に上げない）から読む仮実装。イハの ApiClient / UserSession ができたら差し替える
            var url = ReadText("ServerUrl")?.TrimEnd('/');
            var userId = ReadText("DebugUserId");
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(userId))
            {
                Debug.LogWarning("[Passing] Passing/Resources/ServerUrl.txt と DebugUserId.txt が無いので送信しません");
                yield break;
            }

#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                // 拒否されたら、設定アプリで許可されるまで待つ
                while (!Permission.HasUserAuthorizedPermission(Permission.FineLocation)) yield return new WaitForSeconds(1f);
            }
#endif
            // iOS はここで OS が許可ダイアログを出す（Player Settings の位置情報の説明文が必要）
            Input.location.Start(10f, 5f);

            while (true)
            {
                var status = Input.location.status;
                if (status == LocationServiceStatus.Running)
                    yield return Send(url, userId, Input.location.lastData);
                else if (status != LocationServiceStatus.Initializing)
                    Input.location.Start(10f, 5f); // 位置情報がオフ・拒否だった場合に、次の回で取り直す
                yield return new WaitForSeconds(status == LocationServiceStatus.Initializing ? 1f : IntervalSec);
            }
        }

        IEnumerator Send(string url, string userId, LocationInfo loc)
        {
            var body = JsonUtility.ToJson(new LocationRequest { user_id = userId, lat = loc.latitude, lng = loc.longitude, timestamp = loc.timestamp });
            using var req = UnityWebRequest.Post(url + "/location", body, "application/json");
            req.SetRequestHeader("ngrok-skip-browser-warning", "true");
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[Passing] 送信失敗：{req.error} {req.downloadHandler.text}");
                yield break;
            }
            var ids = JsonUtility.FromJson<LocationResponse>(req.downloadHandler.text).user_ids;
            if (ids.Length == 0) yield break;
            Debug.Log($"[Passing] すれちがい：{string.Join(", ", ids)}");
            OnPassed?.Invoke(ids);
        }

        static string ReadText(string name)
        {
            var asset = Resources.Load<TextAsset>(name);
            return asset == null ? null : asset.text.Trim();
        }
    }
}
