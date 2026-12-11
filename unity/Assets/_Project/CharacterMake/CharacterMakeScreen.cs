using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

// 担当：イハ（仮実装：らいと）。起動時の画面：名前・性別・色を選んで登録する。
// 登録済みなら、そのまま次の画面（叫びが未登録なら録画、登録済みなら広場）へ進む。
// shortcut: 見た目は OnGUI の仮のもの。全体UI（イハ）が決まったら作り替える
public class CharacterMakeScreen : MonoBehaviour
{
    static readonly string[] Genders = { "male", "female", "other" };
    static readonly string[] GenderLabels = { "男", "女", "その他" };
    static readonly string[] Colors = { "#2F80FF", "#FF4A3D", "#2FC45A", "#FFD400", "#A45CFF", "#FF8AD0", "#FF8A00", "#333333" };

    [Serializable] class NewUser { public string name; public string gender; public Face avatar; public string color; }
    [Serializable] class Created { public string user_id; }

    string userName = "", serverUrl = "", message = "";
    int gender = 2, color;
    bool busy = true;

    readonly Face face = new Face();
    ShoutCharacter preview; // 顔を作っている時に見せるキャラ（あれば顔の画面）
    int part;               // 0=目 1=眉 2=口
    static readonly string[] Parts = { "め", "まゆ", "くち" };

    IEnumerator Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        serverUrl = UserSession.ServerUrl;
        var id = UserSession.UserId;
        if (id != "" && serverUrl != "")
        {
            message = "読み込み中…";
            using var user = Get($"/users/{id}");
            yield return user.SendWebRequest();
            // サーバー（FastAPI）が「user not found」と返した時だけ、いない（DB を作り直した等）として登録し直す。
            // ngrok やサーバーが止まっている時も 404 が返るが、それは通信できないだけなので ID は消さずに先へ進む
            if (!UserMissing(user)) { yield return Proceed(id); yield break; }
            UserSession.ClearUserId();
            message = "";
        }
        busy = false;
    }

    // FastAPI の GET /users/{id} が「ユーザーがいない」と返したか（本文が {"detail":"user not found"}）
    static bool UserMissing(UnityWebRequest request) => ServerSaidNotFound(request, "user not found");

    // FastAPI の GET /media/{id} が「まだ録画していない」と返したか（本文が {"detail":"not found"}）
    static bool MediaMissing(UnityWebRequest request) => ServerSaidNotFound(request, "not found");

    // 404 の本文が FastAPI の {"detail":"…"} の形で、その文のときだけ true。
    // ngrok やサーバーが止まっている時の 404 は本文がちがうので false（通信できないだけと考える）
    static bool ServerSaidNotFound(UnityWebRequest request, string detail) =>
        request.responseCode == 404 && request.downloadHandler != null
        && (request.downloadHandler.text ?? "").Contains($"\"detail\":\"{detail}\"");

    // 叫びが未登録なら録画、登録済み（または通信できない）なら広場
    IEnumerator Proceed(string id)
    {
        using var media = Get($"/media/{id}");
        yield return media.SendWebRequest();
        SceneFade.Load(MediaMissing(media) ? "Recording" : "Forest");
    }

    UnityWebRequest Get(string path)
    {
        var request = UnityWebRequest.Get(UserSession.ServerUrl + path);
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 10;
        return request;
    }

    public IEnumerator Register(string name, string genderValue, string colorValue)
    {
        busy = true;
        message = "登録中…";
        var body = JsonUtility.ToJson(new NewUser { name = name.Trim(), gender = genderValue, color = colorValue, avatar = face });
        using var request = UnityWebRequest.Post(UserSession.ServerUrl + "/users", body, "application/json");
        request.SetRequestHeader("ngrok-skip-browser-warning", "true");
        request.timeout = 15;
        yield return request.SendWebRequest();
        if (request.result != UnityWebRequest.Result.Success)
        {
            message = $"登録に失敗：{request.error}";
            busy = false;
            yield break;
        }
        UserSession.SaveUserId(JsonUtility.FromJson<Created>(request.downloadHandler.text).user_id);
        SceneFade.Load("Recording");
    }

    void OnGUI()
    {
        // 切り欠きを避けた範囲に、高さを 400 として描く
        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        GUI.skin.label.fontSize = GUI.skin.button.fontSize = GUI.skin.textField.fontSize = 18;

        if (preview != null) { FaceGUI(); return; }

        GUILayout.BeginArea(new Rect((safe.width / scale - 440) / 2, 5, 440, 390), GUI.skin.box);
        GUI.enabled = !busy;
        GUILayout.Label("なまえ");
        userName = PhoneTextField.Draw("name", userName, 20, 34);
        GUILayout.Label("性別（声の判定に使います）");
        gender = GUILayout.Toolbar(gender, GenderLabels, GUILayout.Height(38));
        GUILayout.Label("いろ");
        GUILayout.BeginHorizontal();
        for (int i = 0; i < Colors.Length; i++)
        {
            ColorUtility.TryParseHtmlString(Colors[i], out var c);
            var area = GUILayoutUtility.GetRect(46, 46);
            if (i == color) GUI.DrawTexture(area, Texture2D.whiteTexture);
            if (GUI.Button(area, GUIContent.none, GUIStyle.none)) color = i;
            GUI.DrawTexture(new Rect(area.x + 5, area.y + 5, area.width - 10, area.height - 10), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 0);
        }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("かおを作る", GUILayout.Height(34))) OpenFace();
        GUI.enabled = !busy && userName.Trim() != "" && serverUrl.Trim() != "";
        if (GUILayout.Button("決定", GUILayout.Height(40)))
        {
            UserSession.SaveServerUrl(serverUrl);
            StartCoroutine(Register(userName, Genders[gender], Colors[color]));
        }
        GUI.enabled = !busy;
        GUILayout.Label(message);
        GUILayout.Label("接続先");
        serverUrl = PhoneTextField.Draw("url", serverUrl, 200, 28);
        GUI.enabled = true;
        GUILayout.EndArea();
    }

    // 顔の画面：左で選んで、右のキャラで確かめる
    public void OpenFace()
    {
        var model = Resources.Load<GameObject>("PlazaCharacter");
        if (model == null) { message = "キャラのモデルがありません"; return; }
        preview = Instantiate(model, Vector3.zero, Quaternion.identity).AddComponent<ShoutCharacter>();
        ColorUtility.TryParseHtmlString(Colors[color], out var c);
        preview.Tint(c);
        preview.SetFace(face);
        // 顔が画面の右半分に大きく映る位置（キャラは +Z 向き）
        var view = Camera.main.transform;
        view.SetPositionAndRotation(new Vector3(0.55f, 1.65f, 2.2f), Quaternion.Euler(0, 180, 0));
        Camera.main.fieldOfView = 40;
    }

    void FaceGUI()
    {
        GUILayout.BeginArea(new Rect(10, 10, 300, 380), GUI.skin.box);
        part = GUILayout.Toolbar(part, Parts, GUILayout.Height(40));
        var (number, x, y, count) = part switch
        {
            0 => (face.eye, face.eyeX, face.eyeY, Face.Eyes),
            1 => (face.brow, face.browX, face.browY, Face.Brows),
            _ => (face.mouth, face.mouthX, face.mouthY, Face.Mouths),
        };

        GUILayout.Space(8);
        GUILayout.Label("かたち");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("◀", GUILayout.Height(40))) number = (number + count - 1) % count;
        GUILayout.Label($"{number + 1} / {count}", GUILayout.Width(70));
        if (GUILayout.Button("▶", GUILayout.Height(40))) number = (number + 1) % count;
        GUILayout.EndHorizontal();

        GUILayout.Label("いち");
        if (GUILayout.Button("上", GUILayout.Height(38))) y++;
        GUILayout.BeginHorizontal();
        // 口の左右：こちらを向いたキャラなので、画面の左がキャラの +X
        if (GUILayout.Button(part == 2 ? "左" : "せまく", GUILayout.Height(38))) x += part == 2 ? 1 : -1;
        if (GUILayout.Button(part == 2 ? "右" : "ひろく", GUILayout.Height(38))) x += part == 2 ? -1 : 1;
        GUILayout.EndHorizontal();
        if (GUILayout.Button("下", GUILayout.Height(38))) y--;
        x = Mathf.Clamp(x, -Face.MaxStep, Face.MaxStep);
        y = Mathf.Clamp(y, -Face.MaxStep, Face.MaxStep);
        if (GUILayout.Button("元の位置に戻す", GUILayout.Height(30))) x = y = 0;

        if (part == 0) { face.eye = number; face.eyeX = x; face.eyeY = y; }
        else if (part == 1) { face.brow = number; face.browX = x; face.browY = y; }
        else { face.mouth = number; face.mouthX = x; face.mouthY = y; }
        if (GUI.changed) preview.SetFace(face);

        GUILayout.Space(6);
        if (GUILayout.Button("できた", GUILayout.Height(40)))
        {
            Destroy(preview.gameObject);
            preview = null;
        }
        GUILayout.EndArea();
    }
}
