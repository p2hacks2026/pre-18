using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// iPhone / iPad：録画画面を開いた時に、マイクの許可を求める（担当：けんじ）。
/// 録音を始めてから確認が出ると、最初の録音が無音になるおそれがあるため。
/// Android は録画画面（RecordingScreen）が自分で求めるので、ここでは何もしない。
/// アプリ起動時に自動で動く（シーンに置かなくてよい）。
/// </summary>
static class MicPermission
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Application.platform != RuntimePlatform.IPhonePlayer) return; // iPad もここに含まれる
        SceneManager.sceneLoaded += (scene, _) =>
        {
            if (scene.name == "Recording" && !Application.HasUserAuthorization(UserAuthorization.Microphone))
                Application.RequestUserAuthorization(UserAuthorization.Microphone);
        };
    }
}
