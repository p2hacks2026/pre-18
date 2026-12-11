using UnityEngine;
using UnityEngine.SceneManagement;

// 担当：イハ。バトル（Greeting）の背景に、島と会場（野外ステージ・闘技場など）を出す。2 人は会場の床の上で戦う。
// 開くたびに、BattleStageSettings の Venues からランダムで 1 つえらぶ。
// バトルの立ち位置（BattleDirector の原点）が会場の床のまん中に来るように、島と会場をまとめて動かす。
// 置き方は Assets/_Project/Greeting/Resources/BattleStageSettings で変える。シーンには置かない（開いた時に自分で作る）。
public static class BattleStage
{
    const string SceneName = "Greeting";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Watch()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName) return;
        var settings = Resources.Load<BattleStageSettings>("BattleStageSettings");
        var venue = settings != null ? settings.Pick() : null;
        if (venue == null) return;                      // 会場が無ければ、背景は前のまま

        // 1. 島の上と同じ並びで、島と会場を 1 つの入れ物に入れる
        var root = new GameObject("BattleStage").transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        if (venue.withIsland && settings.island != null)
            Object.Instantiate(settings.island, settings.islandPosition, Quaternion.identity, root).name = settings.island.name;
        var place = Object.Instantiate(venue.model, venue.position, Quaternion.Euler(venue.rotation), root).transform;
        place.localScale = venue.scale;
        place.name = venue.model.name;

        // 2. 会場の床のまん中を、上から当たり判定で探す（取れなければ、原点の高さ 1m として計算）
        Physics.SyncTransforms();
        var center = place.TransformPoint(Vector3.zero);
        var floor = place.TransformPoint(new Vector3(0f, 1f, 0f));
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(center + Vector3.up * 6f, Vector3.down, 12f))
        {
            if (!hit.collider.transform.IsChildOf(place) || hit.normal.y < 0.7f) continue;
            if (hit.point.y > best) { best = hit.point.y; floor = hit.point; }
        }

        // 3. 正面から見て、会場の奥が 2 人の後ろに来る向きに回す（カメラは -Z から +Z を見ている）
        var front = place.rotation * Vector3.forward;   // 会場の正面（客席・カメラの方向）
        float yaw = 180f - Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg + settings.turn;
        var turnRot = Quaternion.Euler(0f, yaw, 0f);
        root.SetPositionAndRotation(-(turnRot * floor) - settings.offset, turnRot);
        if (venue.changeSky && Camera.main != null)     // 会場ごとの空の色（夕暮れなど）
        {
            Camera.main.clearFlags = CameraClearFlags.SolidColor;
            Camera.main.backgroundColor = venue.skyColor;
        }
        Debug.Log($"[BattleStage] 会場：{venue.name}");
    }
}