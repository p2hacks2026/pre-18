using UnityEngine;
using UnityEngine.SceneManagement;

// 担当：イハ。バトル（Greeting）の背景に、島と野外ステージを出す。2 人はステージの上で戦う。
// バトルの立ち位置（BattleDirector の原点）が、ステージの床のまん中に来るように、島とステージをまとめて動かす。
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
        if (settings == null || settings.stage == null) return;

        // 1. 広場と同じ並びで、島とステージを 1 つの入れ物に入れる
        var root = new GameObject("BattleStage").transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, scene);
        if (settings.island != null)
            Object.Instantiate(settings.island, settings.islandPosition, Quaternion.identity, root).name = settings.island.name;
        var stage = Object.Instantiate(settings.stage, settings.stagePosition, Quaternion.Euler(settings.stageRotation), root).transform;
        stage.localScale = settings.stageScale;
        stage.name = settings.stage.name;

        // 2. ステージの床のまん中を、上から当たり判定で探す（取れなければ、床の高さ 1m として計算）
        Physics.SyncTransforms();
        var center = stage.TransformPoint(Vector3.zero);
        var floor = stage.TransformPoint(new Vector3(0f, 1f, 0f));
        float best = float.NegativeInfinity;
        foreach (var hit in Physics.RaycastAll(center + Vector3.up * 6f, Vector3.down, 12f))
        {
            if (!hit.collider.transform.IsChildOf(stage) || hit.normal.y < 0.7f) continue;
            if (hit.point.y > best) { best = hit.point.y; floor = hit.point; }
        }

        // 3. 客席の側から見て、ステージの奥のかべが 2 人の後ろに来る向きに回す（カメラは -Z から +Z を見ている）
        var front = stage.rotation * Vector3.forward;   // ステージの正面（客席の方向）
        float yaw = 180f - Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg + settings.turn;
        var turnRot = Quaternion.Euler(0f, yaw, 0f);
        root.SetPositionAndRotation(-(turnRot * floor) - settings.offset, turnRot);
    }
}