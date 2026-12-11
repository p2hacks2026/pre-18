using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：らいと。広場：すれちがった人を並べて、画面に映っている人を順番に叫ばせる。
// 広場のシーンを開くと自動で作られる（シーンには置かない）。
public class PlazaCrowd : MonoBehaviour
{
    const string SceneName = "Forest";
    const int MaxPeople = 16;      // 増やすと重くなる。新しくすれちがった人を優先
    const float RefreshSec = 15f;  // 新しい人がいないか見に行く間隔
    const float ShoutGapSec = 3f;  // 叫び終わってから次の人までの間
    const float MaxDistance = 25f; // これより遠い人は叫ばせない

    [Serializable] class Passing_ { public string user_id; }
    [Serializable] class Passings { public Passing_[] passings; }
    [Serializable] class UserInfo { public string color; public Face avatar; }

    readonly List<ShoutCharacter> people = new List<ShoutCharacter>();
    Vector3 center; // 自分のキャラの出発点。この周りに並べる
    int spot;       // 次に試す場所の番号

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SceneName) new GameObject(nameof(PlazaCrowd)).AddComponent<PlazaCrowd>();
    }

    IEnumerator Start()
    {
        var me = UserSession.UserId;
        if (me == "" || UserSession.ServerUrl == "") yield break;
        Debug.Log($"[Plaza] 自分の user_id：{me}");
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) center = player.transform.position;
        StartCoroutine(Shout());
        while (true)
        {
            yield return Refresh(me);
            yield return new WaitForSeconds(RefreshSec);
        }
    }

    // 画面を移る時は、叫び声を止める
    void OnDestroy() => ShoutPlayer.Stop();

    IEnumerator Refresh(string me)
    {
        string json = null;
        yield return Get($"/passings/{me}", text => json = text);
        if (json == null) yield break;
        foreach (var p in JsonUtility.FromJson<Passings>(json).passings)
        {
            if (people.Count >= MaxPeople) yield break;
            if (people.Exists(c => c.userId == p.user_id)) continue;
            var color = Color.gray;
            Face face = null;
            yield return Get($"/users/{p.user_id}", text =>
            {
                var info = JsonUtility.FromJson<UserInfo>(text);
                face = info.avatar;
                if (ColorUtility.TryParseHtmlString(info.color, out var c)) color = c;
            });
            Add(p.user_id, color, face);
        }
    }

    void Add(string userId, Color color, Face face)
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (model == null) { Debug.LogWarning("[Plaza] Plaza/Resources/PlazaCharacter がありません"); return; }
        Vector3 position;
        do
        {
            if (spot >= 48) return; // 立てる場所が足りない
            position = center + Spot(spot++);
        }
        while (!OnGround(ref position));
        var toCenter = center - position;
        var facing = Quaternion.LookRotation(new Vector3(toCenter.x, 0f, toCenter.z)); // 中央を向く
        var character = Instantiate(model, position, facing, transform).AddComponent<ShoutCharacter>();
        character.userId = userId;
        character.Tint(color);
        character.SetFace(face);
        people.Add(character);
    }

    // 出発点と同じくらいの高さの地面がある所だけに立たせる（川の底・屋根の上・島の外を避ける）
    bool OnGround(ref Vector3 position)
    {
        if (!Physics.Raycast(position + Vector3.up * 3f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (Mathf.Abs(hit.point.y - center.y) > 1f) return false;
        // 噴水やベンチなどに重なる場所は避ける
        if (Physics.CheckCapsule(hit.point + Vector3.up * 0.7f, hit.point + Vector3.up * 1.7f, 0.5f, ~0, QueryTriggerInteraction.Ignore)) return false;
        position = hit.point;
        return true;
    }

    // 中央（自分の出る場所）を囲むように、内側の輪に8人、外側の輪に8人
    public static Vector3 Spot(int index)
    {
        float angle = (index % 8) * 45f + (index / 8) * 22.5f;
        return Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (4f + (index / 8) * 3f);
    }

    // shortcut: 同時に叫ぶのは1人だけ。にぎやかさが足りなければ、間隔を縮めるか複数人にする
    IEnumerator Shout()
    {
        int next = 0;
        while (true)
        {
            yield return new WaitForSeconds(ShoutGapSec);
            var camera = Camera.main;
            if (camera == null) continue;
            for (int i = 0; i < people.Count; i++)
            {
                int index = (next + i) % people.Count;
                if (!Visible(camera, people[index].transform.position + Vector3.up)) continue;
                next = index + 1;
                bool done = false;
                ShoutPlayer.Play(people[index].userId, () => done = true);
                while (!done) yield return null;
                break;
            }
        }
    }

    public static bool Visible(Camera camera, Vector3 point)
    {
        var v = camera.WorldToViewportPoint(point);
        return v.z > 0f && v.z < MaxDistance && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
    }

    IEnumerator Get(string path, Action<string> done)
    {
        using var request = UnityWebRequest.Get(UserSession.ServerUrl + path);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        yield return request.SendWebRequest();
        if (request.result == UnityWebRequest.Result.Success) done(request.downloadHandler.text);
        else Debug.LogWarning($"[Plaza] 取得に失敗：{request.error}");
    }
}
