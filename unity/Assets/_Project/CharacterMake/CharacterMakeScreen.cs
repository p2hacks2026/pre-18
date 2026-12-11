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

    [Serializable] class NewUser { public string name; public string gender; public Empty avatar = new Empty(); public string color; }
    [Serializable] class Empty { }
    [Serializable] class Created { public string user_id; }

    string userName = "", serverUrl = "", message = "";
    int gender = 2, color;
    bool busy = true;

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
            // 404 はサーバーにいない（DB を作り直した等）ので、登録し直す。通信できないだけなら先へ進む
            if (user.responseCode != 404) { yield return Proceed(id); yield break; }
            UserSession.ClearUserId();
            message = "";
        }
        busy = false;
    }

    // 叫びが未登録なら録画、登録済みなら広場
    IEnumerator Proceed(string id)
    {
        using var media = Get($"/media/{id}");
        yield return media.SendWebRequest();
        SceneManager.LoadScene(media.responseCode == 404 ? "Recording" : "Forest");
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
        var body = JsonUtility.ToJson(new NewUser { name = name.Trim(), gender = genderValue, color = colorValue });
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
        SceneManager.LoadScene("Recording");
    }

    void OnGUI()
    {
        // 切り欠きを避けた範囲に、高さを 400 として描く
        var safe = Screen.safeArea;
        float scale = safe.height / 400f;
        GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, Screen.height - safe.yMax, 0), Quaternion.identity, new Vector3(scale, scale, 1));
        GUI.skin.label.fontSize = GUI.skin.button.fontSize = GUI.skin.textField.fontSize = 18;

        GUILayout.BeginArea(new Rect((safe.width / scale - 440) / 2, 10, 440, 390), GUI.skin.box);
        GUI.enabled = !busy;
        GUILayout.Label("なまえ");
        userName = GUILayout.TextField(userName, 20, GUILayout.Height(34));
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
        GUILayout.Space(8);
        GUI.enabled = !busy && userName.Trim() != "" && serverUrl.Trim() != "";
        if (GUILayout.Button("決定", GUILayout.Height(46)))
        {
            UserSession.SaveServerUrl(serverUrl);
            StartCoroutine(Register(userName, Genders[gender], Colors[color]));
        }
        GUI.enabled = !busy;
        GUILayout.Label(message);
        GUILayout.Label("接続先");
        serverUrl = GUILayout.TextField(serverUrl);
        GUI.enabled = true;
        GUILayout.EndArea();
    }
}
