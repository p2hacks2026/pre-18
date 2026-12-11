using System;

// 担当：らいと。GET /battles が返す形（CLAUDE.md の「対戦結果」）。JsonUtility でそのまま読める
[Serializable]
public class BattleData
{
    public string status, winner_id, story;
    public Fighter me, opponent;

    [Serializable]
    public class Fighter
    {
        public string user_id, name, move_name, effect, rank, trait;
        public int level, spirit, luck, total;
    }
}
