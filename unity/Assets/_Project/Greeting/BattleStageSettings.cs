using System;
using UnityEngine;

// 担当：イハ。バトルの背景にする「島」と「会場（野外ステージ・闘技場など）」と、その置き方。
// Project の Assets/_Project/Greeting/Resources/BattleStageSettings をクリックすると、右の Inspector で変えられる。
// バトルを開くたびに、Venues の中から 1 つをランダムでえらぶ（Weight が大きいほど出やすい。0 だと出ない）。
// 位置・向き・大きさは島の上での値。会場の床のまん中が、バトルの立ち位置になる。
[CreateAssetMenu(fileName = "BattleStageSettings", menuName = "Battle/Stage Settings")]
public class BattleStageSettings : ScriptableObject
{
    [Serializable]
    public class Venue
    {
        [Tooltip("見分けるための名前（何でもよい）")]
        public string name = "会場";
        [Tooltip("会場のモデル（Assets/Plaza/Models の中）")]
        public GameObject model;
        [Tooltip("島の上での位置")]
        public Vector3 position;
        [Tooltip("島の上での向き（度）")]
        public Vector3 rotation;
        [Tooltip("大きさ")]
        public Vector3 scale = Vector3.one;
        [Tooltip("まわりに島も出すか")]
        public bool withIsland = true;
        [Tooltip("出やすさ。2 つとも 1 なら半分ずつ。0 にすると出ない")]
        [Min(0)] public float weight = 1f;
        [Tooltip("空の色を変えるか（オフなら、バトルの画面のカメラの色のまま）")]
        public bool changeSky;
        [Tooltip("空の色（changeSky がオンの時）")]
        public Color skyColor = new Color(0.30f, 0.20f, 0.42f);
    }

    [Tooltip("島のモデル（Assets/Plaza/Models/IslandMap）。空にすると島は出さない")]
    public GameObject island;
    [Tooltip("広場での島の位置")]
    public Vector3 islandPosition = new Vector3(12.129577f, 0f, 16.812477f);

    [Tooltip("バトルの会場の一覧。開くたびに、この中から 1 つをランダムでえらぶ")]
    public Venue[] venues = new Venue[0];

    [Tooltip("会場を見る向きを回す（度）。0 = 正面（客席・カメラの側）から、奥を背にして映す")]
    public float turn = 0f;
    [Tooltip("立ち位置を、会場の床のまん中からずらす（m）。x = 左右、y = 高さ、z = 奥（+）／手前（-）")]
    public Vector3 offset = Vector3.zero;

    // Weight にしたがって 1 つえらぶ（えらべる物が無ければ null）
    public Venue Pick()
    {
        float total = 0f;
        foreach (var v in venues) if (v != null && v.model != null) total += v.weight;
        if (total <= 0f) return null;
        float r = UnityEngine.Random.value * total;
        foreach (var v in venues)
        {
            if (v == null || v.model == null || v.weight <= 0f) continue;
            if ((r -= v.weight) <= 0f) return v;
        }
        return null;
    }
}