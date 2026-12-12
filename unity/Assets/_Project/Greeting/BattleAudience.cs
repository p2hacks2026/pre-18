using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// 担当：イハ。バトルの観客：今まで戦った人（すれちがいのログの人）を、会場の両わきに並べる。
// ログが取れない時は、色ちがいのモブを並べる（エディタで試せるように）。BattleDirector が持つ。
// 設定は BattleExtrasSettings の「観客」。
public class BattleAudience
{
    [Serializable] class Passing_ { public string user_id, name; public int count; }
    [Serializable] class Passings { public Passing_[] passings; }
    [Serializable] class UserInfo { public string color; public Face avatar; }

    static readonly Color[] MobColors =
    {
        new Color(0.95f, 0.45f, 0.45f), new Color(0.45f, 0.7f, 1f), new Color(0.5f, 0.85f, 0.5f),
        new Color(1f, 0.8f, 0.35f), new Color(0.75f, 0.55f, 0.95f), new Color(0.35f, 0.85f, 0.85f),
        new Color(1f, 0.6f, 0.8f), new Color(0.65f, 0.65f, 0.65f),
    };

    readonly List<BattleFan> fans = new List<BattleFan>();

    /// <summary>観客を並べる（ログとそれぞれの色・顔をサーバーから取る間、待つ）</summary>
    public IEnumerator Spawn(MonoBehaviour runner, GameObject model, params string[] fighters)
    {
        Clear();
        var s = BattleExtrasSettings.Current;
        var people = new List<(Color color, Face face, string id)>();

        // ログの人（すれちがった回数が多い人から。戦っている 2 人は除く）
        var me = UserSession.UserId;
        var server = UserSession.ServerUrl;
        Passing_[] list = null;
        if (me != "" && server != "")
            yield return Get($"{server}/passings/{me}", text => list = JsonUtility.FromJson<Passings>(text).passings);
        if (list != null)
        {
            var sorted = new List<Passing_>(list);
            sorted.RemoveAll(p => Array.IndexOf(fighters, p.user_id) >= 0);
            sorted.Sort((a, b) => b.count.CompareTo(a.count));
            foreach (var p in sorted)
            {
                if (people.Count >= s.audienceMax) break;
                UserInfo info = null;
                yield return Get($"{server}/users/{p.user_id}", text => info = JsonUtility.FromJson<UserInfo>(text));
                var color = MobColors[people.Count % MobColors.Length];
                if (info != null && ColorUtility.TryParseHtmlString(info.color, out var c)) color = c;
                people.Add((color, info?.avatar, p.user_id));
            }
        }
        if (people.Count == 0)
            for (int i = 0; i < Mathf.Min(s.audienceMob, s.audienceMax); i++) people.Add((MobColors[i % MobColors.Length], null, ""));
        Arrange(runner, model, people, server);
    }

    /// <summary>bot（色ちがいのモブ）だけを、すぐに並べる（サーバーを待たない。現地からの中継で、観客がいない時の代わり）</summary>
    public void SpawnMobs(GameObject model)
    {
        Clear();
        var s = BattleExtrasSettings.Current;
        var people = new List<(Color color, Face face, string id)>();
        for (int i = 0; i < Mathf.Max(1, Mathf.Min(s.audienceMob, s.audienceMax)); i++) people.Add((MobColors[i % MobColors.Length], null, ""));
        Arrange(null, model, people, "");
    }

    void Arrange(MonoBehaviour runner, GameObject model, List<(Color color, Face face, string id)> people, string server)
    {
        var s = BattleExtrasSettings.Current;
        // 左右に分けて、2 列にずらして並べる（会場の床に立たせる）
        for (int i = 0; i < people.Count; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            int slot = i / 2;
            int perSide = Mathf.Max(1, (people.Count + 1) / 2);
            float depth = Mathf.Lerp(s.audienceDepth.x, s.audienceDepth.y, perSide == 1 ? 0.5f : (float)slot / (perSide - 1));
            float x = side * (slot % 2 == 0 ? s.audienceSide.x : s.audienceSide.y);
            bool standing = Ground(new Vector3(x, 0f, depth), out var at);
            if (!standing) (side < 0f ? floatingLeft : floatingRight).Add(at);   // 足場が無い人（下にビルを建てる）
            var body = UnityEngine.Object.Instantiate(model, at, Quaternion.identity);
            body.name = "Fan" + i;
            var character = body.AddComponent<ShoutCharacter>();
            character.Tint(people[i].color);
            character.SetFace(people[i].face);
            var fan = body.AddComponent<BattleFan>();
            fan.Setup(at, new Vector3(0f, 0f, -1.5f), i);   // まん中の少し手前（カメラの方）を向く
            fan.userId = people[i].id;
            fan.color = people[i].color;
            fans.Add(fan);
            if (fan.userId != "" && server != "" && runner != null) runner.StartCoroutine(LoadVoice(fan, server));   // 声は待たずに、裏で読む
        }
        BuildRoofs();
    }

    // ---- 島の観客（イハ）：広場の島に置いた人が、置いた場所で応援する。誰も置いていなければ bot ----
    [Serializable] class Spot { public string id; public Vector3 position; }
    [Serializable] class Layout { public List<Spot> items = new List<Spot>(); }

    public bool Any => fans.Exists(f => f != null);
    public List<BattleFan> All => fans.FindAll(f => f != null && f.gameObject.activeSelf);
    /// <summary>いちばん人が集まっている所（中継のカメラが映す所）</summary>
    public Vector3 Focus { get; private set; }

    /// <summary>
    /// 広場で島に置いた人（PlazaCrowd が PlayerPrefs にしまった場所）を、バトルの島の同じ場所に立たせる。
    /// バトルの島は、広場の島を BattleStage でまとめて動かした物なので、広場の位置を BattleStage の中の位置として読めば同じ場所になる。
    /// </summary>
    public IEnumerator SpawnIsland(MonoBehaviour runner, GameObject model, params string[] fighters)
    {
        Clear();
        var s = BattleExtrasSettings.Current;
        var root = GameObject.Find("BattleStage");
        var stage = Resources.Load<BattleStageSettings>("BattleStageSettings");
        var island = root != null && stage != null && stage.island != null ? root.transform.Find(stage.island.name) : null;
        if (island == null) yield break;   // 島が無い会場では出さない
        Physics.SyncTransforms();

        var me = UserSession.UserId;
        var server = UserSession.ServerUrl;
        var people = new List<(Color color, Face face, string id)>();
        var places = new List<Vector3>();
        var layout = JsonUtility.FromJson<Layout>(PlayerPrefs.GetString("Plaza." + me, "{}")) ?? new Layout();
        foreach (var spot in layout.items)
        {
            if (places.Count >= s.islandMax) break;
            if (string.IsNullOrEmpty(spot.id) || Array.IndexOf(fighters, spot.id) >= 0) continue;
            if (!OnIsland(root.transform.TransformPoint(spot.position), island, out var at)) continue;
            UserInfo info = null;
            if (server != "") yield return Get($"{server}/users/{spot.id}", text => info = JsonUtility.FromJson<UserInfo>(text));
            var color = MobColors[people.Count % MobColors.Length];
            if (info != null && ColorUtility.TryParseHtmlString(info.color, out var c)) color = c;
            people.Add((color, info?.avatar, spot.id));
            places.Add(at);
        }

        // 誰もいなければ bot：会場のまわりの島の上に、かたまりで立たせる
        if (people.Count == 0 && s.islandBots > 0)
        {
            var rng = new System.Random(7);
            for (int tries = 0; tries < 40 && places.Count == 0; tries++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                var center = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Mathf.Lerp(s.islandBotDistance.x, s.islandBotDistance.y, (float)rng.NextDouble());
                if (center.z < 2f) continue;   // カメラの手前（-Z）は避け、会場の奥側の島にする
                if (!OnIsland(center, island, out var first)) continue;
                for (int i = 0; i < s.islandBots * 3 && places.Count < s.islandBots; i++)
                {
                    var p = first + new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f) * 4f;
                    if (OnIsland(p, island, out var at) && places.TrueForAll(q => (q - at).sqrMagnitude > 0.5f)) places.Add(at);
                }
            }
            for (int i = 0; i < places.Count; i++) people.Add((MobColors[(i + 3) % MobColors.Length], null, ""));
        }
        if (places.Count == 0) yield break;

        // 人がいちばん集まっている所
        int best = 0, bestCount = -1;
        for (int i = 0; i < places.Count; i++)
        {
            int n = places.FindAll(q => (q - places[i]).sqrMagnitude < 36f).Count;
            if (n > bestCount) { bestCount = n; best = i; }
        }
        Focus = places[best];

        for (int i = 0; i < places.Count; i++)
        {
            var body = UnityEngine.Object.Instantiate(model, places[i], Quaternion.identity);
            body.name = "IslandFan" + i;
            var character = body.AddComponent<ShoutCharacter>();
            character.Tint(people[i].color);
            character.SetFace(people[i].face);
            var fan = body.AddComponent<BattleFan>();
            fan.Setup(places[i], Vector3.zero, i + 20);   // 会場の方を向く
            fan.userId = people[i].id;
            fan.color = people[i].color;
            fans.Add(fan);
            if (fan.userId != "" && server != "") runner.StartCoroutine(LoadVoice(fan, server));
        }
    }

    // 上から当たり判定で、島の地面を探す（会場やキャラの上は除く）
    static bool OnIsland(Vector3 near, Transform island, out Vector3 at)
    {
        at = near;
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(near + Vector3.up * 3f, Vector3.down, 12f))
        {
            if (hit.normal.y < 0.6f || hit.collider.GetComponentInParent<ShoutCharacter>() != null) continue;
            if (hit.point.y <= best) continue;
            best = hit.point.y;
            at = hit.collider.transform.IsChildOf(island) ? hit.point : new Vector3(float.NaN, 0, 0);
        }
        return best > float.NegativeInfinity && !float.IsNaN(at.x);
    }

    [Serializable] class AudioInfo { public string audio_url; }

    // 応援の声を読む。録っていない人は、叫びの声の出だしを代わりにする
    static IEnumerator LoadVoice(BattleFan fan, string server)
    {
        var s = BattleExtrasSettings.Current;
        AudioInfo info = null;
        bool cheer = true;
        yield return Get($"{server}/media/{fan.userId}/cheer", text => info = JsonUtility.FromJson<AudioInfo>(text));
        if ((info == null || string.IsNullOrEmpty(info.audio_url)) && s.shoutAsCheer)
        {
            cheer = false;
            yield return Get($"{server}/media/{fan.userId}", text => info = JsonUtility.FromJson<AudioInfo>(text));
        }
        if (info == null || string.IsNullOrEmpty(info.audio_url) || fan == null) yield break;
        var url = info.audio_url.StartsWith("http") ? info.audio_url : server + info.audio_url;
        using var request = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success || fan == null) yield break;
        fan.voice = DownloadHandlerAudioClip.GetContent(request);
        fan.voiceLength = cheer ? fan.voice.length : Mathf.Min(fan.voice.length, s.shoutCheerSec);
    }

    /// <summary>カットインに出す観客を選ぶ：声のある人を先に、count 人まで（吹き飛んだ人は除く）</summary>
    public List<BattleFan> Pick(System.Random dice, int count)
    {
        var alive = fans.FindAll(f => f != null && f.gameObject.activeSelf && !f.Flying);
        for (int i = alive.Count - 1; i > 0; i--)   // まぜる（サイコロで）
        {
            int j = dice.Next(i + 1);
            (alive[i], alive[j]) = (alive[j], alive[i]);
        }
        var picked = alive.FindAll(f => f.voice != null);
        picked.AddRange(alive.FindAll(f => f.voice == null));
        return picked.GetRange(0, Mathf.Min(count, picked.Count));
    }

    /// <summary>がんばれコール：観客が 1 人ずつ少しずれて、頭の上に声援のふきだしを出す</summary>
    public void Cheer(string[] words, float seconds)
    {
        for (int i = 0; i < fans.Count; i++)
            if (fans[i] != null && words.Length > 0)
                fans[i].Shout(words[(i * 3 + 1) % words.Length], i * 0.12f, seconds - i * 0.12f);
    }

    /// <summary>元気を送る：観客が両手を上げる。光が出てくる場所（観客の足元）を返す</summary>
    public List<Vector3> Give(float seconds)
    {
        var at = new List<Vector3>();
        foreach (var fan in fans)
            if (fan != null && fan.gameObject.activeSelf) { fan.Give(seconds); at.Add(fan.transform.position); }
        return at;
    }

    /// <summary>衝撃を観客に伝える（BattleDirector.Impact から）</summary>
    public void Hit(float power)
    {
        foreach (var fan in fans)
            if (fan != null) fan.Hit(new Vector3(0f, 1f, 0f), power);
    }

    public void Clear()
    {
        foreach (var b in buildings) if (b != null) UnityEngine.Object.Destroy(b);
        buildings.Clear();
        foreach (var fan in fans)
            if (fan != null) UnityEngine.Object.Destroy(fan.gameObject);
        fans.Clear();
    }

    // 上から当たり判定で、足元の床を探す（キャラは除く。取れなければ高さ 0）
    // 足場が無い所（鉄骨のビルのふちの外など）では宙に浮いてしまうので、足場が見つかるまで、まん中の方へずらして探す。
    // 足場は、戦う床（高さ 0）から下 2.5m〜上 1.5m の、上向きの面だけ（はるか下の地面や、上の屋根には立たせない）
    static bool Ground(Vector3 at, out Vector3 found)
    {
        var s = BattleExtrasSettings.Current;
        for (float x = at.x; Mathf.Abs(x) >= s.audienceInnerLimit; x -= Mathf.Sign(at.x) * 0.4f)
            foreach (float dz in new[] { 0f, -0.8f, 0.8f, -1.6f, 1.6f })
                if (Floor(new Vector3(x, 0f, at.z + dz), out found)) return true;
        found = new Vector3(at.x, 0f, at.z);   // どこにも無ければ、戦う床の高さ（下にビルを建てる）
        return false;
    }

    // 足場が無かった人の下に、屋上が戦う床と同じ高さのビルを建てる（左右それぞれ 1 つ）
    readonly List<Vector3> floatingLeft = new List<Vector3>(), floatingRight = new List<Vector3>();
    readonly List<GameObject> buildings = new List<GameObject>();

    void BuildRoofs()
    {
        var s = BattleExtrasSettings.Current;
        foreach (var group in new[] { floatingLeft, floatingRight })
        {
            if (group.Count == 0 || !s.audienceRoof) continue;
            var min = group[0];
            var max = group[0];
            foreach (var p in group) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            const float Margin = 0.9f, Depth = 40f;
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.name = "AudienceRoof";
            UnityEngine.Object.Destroy(roof.GetComponent<Collider>());
            roof.transform.position = new Vector3((min.x + max.x) / 2f, -Depth / 2f, (min.z + max.z) / 2f);
            roof.transform.localScale = new Vector3(max.x - min.x + Margin * 2f, Depth, max.z - min.z + Margin * 2f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", s.audienceRoofColor);
            block.SetColor("_Color", s.audienceRoofColor);
            roof.GetComponent<Renderer>().SetPropertyBlock(block);
            buildings.Add(roof);
        }
        floatingLeft.Clear();
        floatingRight.Clear();
    }

    static bool Floor(Vector3 at, out Vector3 found)
    {
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(at + Vector3.up * 6f, Vector3.down, 12f))
        {
            if (hit.normal.y < 0.7f || hit.point.y > 1.5f || hit.point.y < -2.5f || hit.collider.GetComponentInParent<ShoutCharacter>() != null) continue;
            if (hit.point.y > best) best = hit.point.y;
        }
        found = new Vector3(at.x, best, at.z);
        return best > float.NegativeInfinity;
    }

    static IEnumerator Get(string url, Action<string> done)
    {
        using var request = UnityWebRequest.Get(url);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 5;
        yield return request.SendWebRequest();
        if (request.result == UnityWebRequest.Result.Success) done(request.downloadHandler.text);
    }
}
