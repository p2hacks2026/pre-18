using UnityEngine;

// 担当：イハ。「乱入者あらわる！」の効果音。音のファイルは使わずに、ここで波を計算して作る。
// sin で音の高さ、exp で消えていく速さを決めている。
public static class BattleNoticeSound
{
    public const float CrashVolume = 0.8f;
    public const float AlarmVolume = 0.6f;

    const int Rate = 44100;
    const float AlarmSec = 1.3f;
    const float High = 1320f, Low = 880f;   // 警報の高い音と低い音（Hz）
    const float Switch = 0.11f;              // 高い・低いを切りかえる間隔

    static AudioClip crash, alarm;

    public static AudioClip Crash => crash ??= MakeCrash();

    public static AudioClip Alarm(float length, float hitTime) => alarm ??= MakeAlarm(length, hitTime);

    // ガシャーン：ノイズ ＋ 高い響き ＋ 散らばる破片の音 ＋ 低いドン
    static AudioClip MakeCrash()
    {
        var random = new System.Random(3);   // 毎回同じ音にしたいので種を固定
        float[] ring = { 2350f, 3710f, 5120f, 6830f };
        var shards = new (float time, float freq)[18];
        for (int i = 0; i < shards.Length; i++)
            shards[i] = (0.05f + (float)random.NextDouble() * 0.7f, 3000f + (float)random.NextDouble() * 5000f);

        var data = new float[(int)(Rate * 1.2f)];
        float low = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            low += (noise - low) * 0.08f;   // ノイズをならして低い音にする

            float s = noise * Decay(t, 14f) * 0.8f + low * Decay(t, 6f) * 1.6f;
            foreach (var f in ring) s += Sin(f, t) * Decay(t, 7f) * 0.12f;
            foreach (var (time, freq) in shards)
            {
                float u = t - time;
                if (u >= 0f && u < 0.08f) s += Sin(freq, u) * Decay(u, 60f) * 0.25f;
            }
            s += Sin(Mathf.Lerp(90f, 40f, t / 0.3f), t) * Decay(t, 8f) * 0.6f;
            data[i] = Mathf.Clamp(s, -1f, 1f);
        }
        return ToClip("NoticeCrash", data);
    }

    // 警報（高い・低いを交互に）と、hitTime に文字が出る時のドン
    static AudioClip MakeAlarm(float length, float hitTime)
    {
        var random = new System.Random(7);
        var data = new float[(int)(Rate * length)];
        float phase = 0f;   // 高さを切りかえても波がとぎれないように、位相を足していく
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / Rate;
            float s = 0f;

            if (t < AlarmSec)
            {
                int n = (int)(t / Switch);
                float inside = t - n * Switch;
                phase += (n % 2 == 0 ? High : Low) / Rate;

                float wave = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * phase) * 3f, -1f, 1f) * 0.7f   // 角ばらせてとがった音に
                           + Mathf.Sin(4f * Mathf.PI * phase) * 0.15f;
                float gate = Mathf.Clamp01(inside / 0.005f) * Mathf.Clamp01((Switch - inside) / 0.015f);
                s += wave * gate * Mathf.Clamp01((AlarmSec - t) / 0.2f) * 0.45f;
            }

            float hit = t - hitTime;
            if (hit >= 0f)
            {
                s += Sin(Mathf.Lerp(110f, 38f, hit / 0.5f), hit) * Decay(hit, 4.5f) * 0.9f;
                s += ((float)random.NextDouble() * 2f - 1f) * Decay(hit, 25f) * 0.5f;
            }
            data[i] = Mathf.Clamp(s, -1f, 1f);
        }
        return ToClip("NoticeAlarm", data);
    }

    static float Sin(float freq, float t) => Mathf.Sin(2f * Mathf.PI * freq * t);

    static float Decay(float t, float speed) => Mathf.Exp(-t * speed);

    static AudioClip ToClip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
