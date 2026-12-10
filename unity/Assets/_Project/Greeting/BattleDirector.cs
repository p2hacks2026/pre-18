using System.Collections;
using UnityEngine;

// 担当：らいと。バトルの進行とカメラ。文字の表示は BattleView。
// 手順1：仮のデータ（Inspector の dummy）で、遭遇 → 自分の技 → 相手の技 → 勝者。
public class BattleDirector : MonoBehaviour
{
    public GameObject model;   // Humanoid のキャラ（mii_temp）
    public BattleData dummy = new BattleData
    {
        me = new BattleData.Fighter { name = "らいと", move_name = "紅蓮双掌波" },
        opponent = new BattleData.Fighter { name = "あいて", move_name = "なぞの叫び" },
    };

    // BattleView が読む
    public string Title { get; private set; } = "";
    public string Caption { get; private set; } = "";
    public float Black { get; private set; }   // 暗転の濃さ 0〜1
    public bool Finished { get; private set; }

    const float Spread = 1.6f;      // 中央から左右への距離
    const float MinTurnSec = 2f;    // 声が取れなくても、この秒数は見せる

    ShoutCharacter left, right;
    Vector3 cameraPosition, cameraTarget;

    void Start() => Replay();

    public void Replay()
    {
        StopAllCoroutines();
        StartCoroutine(Run(dummy));
    }

    public IEnumerator Run(BattleData battle)
    {
        Finished = false;
        if (left == null)
        {
            left = Spawn(-Spread, 135f, new Color(0.35f, 0.6f, 1f));
            right = Spawn(Spread, 225f, new Color(1f, 0.4f, 0.35f));
        }

        // 遭遇：暗転して「！」
        Black = 1f;
        Title = "！";
        Wide();
        Snap();
        yield return new WaitForSeconds(1.2f);
        Title = "";
        for (float t = 0; t < 0.4f; t += Time.deltaTime) { Black = 1f - t / 0.4f; yield return null; }
        Black = 0f;
        yield return new WaitForSeconds(0.8f);

        yield return Turn(left, battle.me, -Spread);
        yield return Turn(right, battle.opponent, Spread);

        // 決着（手順2で点数とキロクを足す）
        Caption = "";
        var winner = battle.winner_id == battle.opponent.user_id && !string.IsNullOrEmpty(battle.winner_id) ? battle.opponent : battle.me;
        Title = $"{winner.name} の勝ち！";
        Focus(winner == battle.me ? -Spread : Spread);
        Finished = true;
    }

    IEnumerator Turn(ShoutCharacter character, BattleData.Fighter fighter, float x)
    {
        Focus(x);
        Caption = fighter.name;
        Title = fighter.move_name;
        yield return new WaitForSeconds(0.6f);

        // userId は番の間だけ入れる（同じ人どうしでも、片方だけ動く）
        character.userId = fighter.user_id;
        float start = Time.time;
        bool done = false;
        if (string.IsNullOrEmpty(fighter.user_id)) done = true;
        else ShoutPlayer.Play(fighter.user_id, () => done = true);
        while (!done || Time.time - start < MinTurnSec) yield return null;
        character.userId = "";

        Title = Caption = "";
        yield return new WaitForSeconds(0.3f);
    }

    ShoutCharacter Spawn(float x, float yaw, Color color)
    {
        var go = Instantiate(model, new Vector3(x, 0, 0), Quaternion.Euler(0, yaw, 0));
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
                if (!m.name.StartsWith("eye")) m.color = color; // 色を選ぶ機能ができるまで固定
        return go.AddComponent<ShoutCharacter>();
    }

    void Wide() { cameraPosition = new Vector3(0, 1.5f, -5f); cameraTarget = new Vector3(0, 1.1f, 0); }
    void Focus(float x) { cameraPosition = new Vector3(x * 0.5f, 1.4f, -3.2f); cameraTarget = new Vector3(x, 1.15f, 0); }

    void Snap()
    {
        var cam = Camera.main.transform;
        cam.position = cameraPosition;
        cam.LookAt(cameraTarget);
    }

    void LateUpdate()
    {
        var cam = Camera.main.transform;
        float k = 1f - Mathf.Exp(-6f * Time.deltaTime); // なめらかに寄る
        cam.position = Vector3.Lerp(cam.position, cameraPosition, k);
        cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(cameraTarget - cameraPosition), k);
    }
}
