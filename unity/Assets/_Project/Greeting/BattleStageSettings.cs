using UnityEngine;

// 担当：イハ。バトルの背景にする「島」と「野外ステージ」と、その置き方。
// Project の Assets/_Project/Greeting/Resources/BattleStageSettings をクリックすると、右の Inspector で変えられる。
// 位置・向き・大きさは、広場（Forest）に置いてあるのと同じ値。ステージの床のまん中が、バトルの立ち位置になる。
[CreateAssetMenu(fileName = "BattleStageSettings", menuName = "Battle/Stage Settings")]
public class BattleStageSettings : ScriptableObject
{
    [Tooltip("島のモデル（Assets/Plaza/Models/IslandMap）。空にすると島は出さない")]
    public GameObject island;
    [Tooltip("広場での島の位置")]
    public Vector3 islandPosition = new Vector3(12.129577f, 0f, 16.812477f);

    [Tooltip("ステージのモデル（Assets/Plaza/Models/OutdoorStage）。空にすると背景は前のまま")]
    public GameObject stage;
    [Tooltip("広場でのステージの位置")]
    public Vector3 stagePosition = new Vector3(41.4f, -0.28f, 20.6f);
    [Tooltip("広場でのステージの向き（度）")]
    public Vector3 stageRotation = new Vector3(0f, -87.033f, 0f);
    [Tooltip("広場でのステージの大きさ")]
    public Vector3 stageScale = new Vector3(2f, 1f, 1f);

    [Tooltip("ステージを見る向きを回す（度）。0 = 客席の側から、ステージの奥のかべ（ハート）を背にして映す")]
    public float turn = 0f;
    [Tooltip("立ち位置を、ステージの床のまん中からずらす（m）。x = 左右、y = 高さ、z = 奥（+）／手前（-）")]
    public Vector3 offset = Vector3.zero;
}