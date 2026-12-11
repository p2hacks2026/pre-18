using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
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
        /// <summary>
        /// 新しくすれちがった相手の user_id が届いたら呼ばれる。あいさつ演出（らいと）はこれを購読する。
        /// 録画・キャラメイク画面にいる間は呼ばずに溜めておき、その画面を出た時にまとめて呼ぶ。
        /// </summary>
        public static event Action<string[]> OnPassed;

        // 【変更ポイント】バトルに割り込まれたくない画面（作業中の動画や入力が消えるため）
        static readonly HashSet<string> HoldScenes = new HashSet<string> { "Recording", "CharacterMake" };
        static readonly List<string> held = new List<string>(); // 溜めている相手の user_id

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

        void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        // 割り込まれたくない画面を出たら、溜めていた分を知らせる
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive || HoldScenes.Contains(scene.name) || held.Count == 0) return;
            var ids = held.ToArray();
            held.Clear();
            OnPassed?.Invoke(ids);
        }

        IEnumerator Start()
        {
            // 登録が終わる（user_id と接続先が決まる）まで待つ
            while (UserSession.UserId == "" || UserSession.ServerUrl == "") yield return new WaitForSeconds(1f);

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
                    yield return Send(UserSession.ServerUrl, UserSession.UserId, Input.location.lastData);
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
            if (HoldScenes.Contains(SceneManager.GetActiveScene().name)) { held.AddRange(ids); yield break; }
            OnPassed?.Invoke(ids);
        }
    }
}
