using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

/// <summary>
/// 발표 영상 "직접 녹화"(2026-11-28 사용자 요청: 정해진 길 대신 직접 걸으며 방 전체를 보여 주고 싶다).
/// 메뉴 [DEPTH 5m > Presentation > 직접 녹화 시작]으로 Play를 켜고 평소처럼 플레이한다.
///   P(또는 Home) = 녹화 시작/멈춤(누를 때마다 Recordings/presentation/free_NN.mp4 한 개, 1920×1080 30fps, 게임 소리 포함)
///   O(또는 End)  = 스포 방지 켜기/끄기(켜면 응시 판정·인형 이동이 멈춰 오래 봐도 이상한 점이 풀리지 않는다. 처음엔 켜짐)
///   F1~F12, Shift+F1 = 방 옮기기(개발용 RoomStartDebug, 본편 씬에서)
/// 상태는 Game 창 위 알림(영상에는 찍히지 않음)과 Console로 알려 준다. Play를 끄면 녹화가 멈추고 저장(이어하기)은 시작 전 값으로 돌아간다.
/// </summary>
[InitializeOnLoad]
public static class PresentationFreeRecorder
{
    const string OutDir = "Recordings/presentation";
    const string ModeKey = "PresentationFreeRecorder.On";
    const int Width = 1920, Height = 1080, Fps = 30;

    static PresentationFreeRecorder() { EditorApplication.playModeStateChanged += OnPlayMode; }

    [MenuItem("DEPTH 5m/Presentation/직접 녹화 시작 (P 녹화, O 스포 방지)")]
    static void StartFree()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[직접 녹화] Play를 멈춘 뒤 다시 실행하세요."); return; }
        SessionState.SetBool(ModeKey, true);
        EditorApplication.isPlaying = true;
    }

    static Session session;

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(ModeKey, false))
        {
            SessionState.SetBool(ModeKey, false);
            session = new Session();
            EditorApplication.update += Tick;
            Notify("직접 녹화 모드: P(또는 Home) 녹화 시작/멈춤 · O(또는 End) 스포 방지(켜짐)");
        }
        else if (s == PlayModeStateChange.ExitingPlayMode && session != null)
        {
            session.End();
            session = null;
            EditorApplication.update -= Tick;
        }
    }

    static void Tick() { session?.Update(); }

    /// <summary>Game 창 위에 잠깐 글자를 띄운다(게임 화면이 아니라 편집기 창 위라 녹화에는 들어가지 않는다).</summary>
    static void Notify(string msg)
    {
        Debug.Log("[직접 녹화] " + msg);
        var gameViewType = System.Type.GetType("UnityEditor.GameView,UnityEditor");
        if (gameViewType == null) return;
        foreach (var w in Resources.FindObjectsOfTypeAll(gameViewType))
            if (w is EditorWindow ew) ew.ShowNotification(new GUIContent(msg), 2.5f);
    }

    class Session
    {
        RecorderController recorder;
        string currentFile;
        float recordStart;
        bool safe = true;
        readonly List<Behaviour> safeDisabled = new List<Behaviour>();
        readonly string savedGame;
        string lastScene;
        float nextSafe;
        FreeRecordKeys keys;

        public Session()
        {
            savedGame = PlayerPrefs.HasKey("save.slot0") ? PlayerPrefs.GetString("save.slot0") : null;
            FreeRecordKeys.ToggleRecord += OnRecordKey;
            FreeRecordKeys.ToggleSafe += OnSafeKey;
        }

        public void Update()
        {
            // 씬이 바뀌면(메뉴 → 본편) 스포 방지를 새 씬에 다시 건다
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene != lastScene) { lastScene = scene; safeDisabled.Clear(); if (safe) ApplySafe(true); nextSafe = Time.realtimeSinceStartup + 0.5f; }
            else if (safe && Time.realtimeSinceStartup >= nextSafe) { ApplySafe(true); nextSafe = Time.realtimeSinceStartup + 0.5f; } // 새로 켜진 것까지(0.5초마다)

            // 키는 게임 프레임 안에서 FreeRecordKeys가 읽어 알려 준다(아래 OnRecordKey / OnSafeKey)
            if (keys == null)
            {
                var go = new GameObject("__FreeRecordKeys");
                Object.DontDestroyOnLoad(go);
                keys = go.AddComponent<FreeRecordKeys>();
            }
        }

        void OnRecordKey() { if (recorder == null) StartRec(); else StopRec(); }

        void OnSafeKey()
        {
            safe = !safe;
            if (!safe) ApplySafe(false); else ApplySafe(true);
            Notify(safe ? "스포 방지 켬(이상한 점이 풀리지 않음)" : "스포 방지 끔(게임 그대로)");
        }

        void ApplySafe(bool on)
        {
            if (on)
            {
                foreach (var g in Object.FindObjectsByType<GazeTarget>(FindObjectsInactive.Include)) Off(g);
                foreach (var d in Object.FindObjectsByType<DollStepper>(FindObjectsInactive.Include)) Off(d);
            }
            else
            {
                foreach (var b in safeDisabled) if (b != null) b.enabled = true;
                safeDisabled.Clear();
            }
        }

        void Off(Behaviour b) { if (b != null && b.enabled) { b.enabled = false; safeDisabled.Add(b); } }

        void StartRec()
        {
            Directory.CreateDirectory(OutDir);
            int n = 1;
            while (File.Exists($"{OutDir}/free_{n:00}.mp4")) n++;
            currentFile = $"{OutDir}/free_{n:00}";
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "PresentationFree";
            movie.Enabled = true;
            // 화질: "High" 프리셋은 약 8Mbps라 노이즈 많은 화면(파란 방·VHS)이 장면 바뀔 때 뭉개졌다(2026-11-28) → 60Mbps, 키프레임 0.5초마다
            movie.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Custom, TargetBitRate = 60f, GopSize = 15, KeyframeDistance = 15 };
            movie.CaptureAudio = true;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = Width, OutputHeight = Height };
            movie.OutputFile = currentFile;
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = Fps;
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.CapFrameRate = true;
            RecorderOptions.VerboseMode = false;
            recorder = new RecorderController(settings);
            recorder.PrepareRecording();
            recorder.StartRecording();
            recordStart = Time.realtimeSinceStartup;
            Notify($"● 녹화 중 — {Path.GetFileName(currentFile)}.mp4 (P로 멈춤)");
        }

        void StopRec()
        {
            if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
            recorder = null;
            Notify($"■ 저장됨 — {Path.GetFileName(currentFile)}.mp4 ({Time.realtimeSinceStartup - recordStart:F0}초)");
        }

        public void End()
        {
            FreeRecordKeys.ToggleRecord -= OnRecordKey;
            FreeRecordKeys.ToggleSafe -= OnSafeKey;
            if (keys != null) Object.Destroy(keys.gameObject);
            if (recorder != null) StopRec();
            ApplySafe(false);
            if (savedGame == null) PlayerPrefs.DeleteKey("save.slot0"); else PlayerPrefs.SetString("save.slot0", savedGame);
            PlayerPrefs.Save();
        }
    }
}
