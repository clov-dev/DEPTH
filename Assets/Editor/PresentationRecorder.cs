using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

/// <summary>
/// 발표 영상(2026-11-30) 촬영 도구. 기획: production/video/presentation-video-plan.md §4~5.
/// Play 중에 정해진 길을 1인칭으로 천천히 걸으며(CharacterController.Move — 발소리가 실제로 난다) Unity Recorder로 클립마다 MP4(소리 포함)를 찍는다.
/// 스포 방지: 응시 판정(GazeTarget)은 규칙 설명 클립(05)과 엔딩(19)의 대상만 켜고 모두 끈다. 인형 이동·계단 되돌리기도 끈다.
/// 저장(이어하기)은 촬영 전 값으로 되돌린다(시작하기·방 이동이 저장을 바꾼다).
/// 실행: [DEPTH 5m > Presentation > Record All] / [Record Tour Only] / [Record Ending Only] / [Preview First Frames](정지 화면만)
/// 결과: Recordings/presentation/NN_name.mp4 (깃 제외), 첫 화면 production/qa/evidence/presentation/NN_name.png
/// </summary>
[InitializeOnLoad]
public static class PresentationRecorder
{
    const string OutDir = "Recordings/presentation";
    const string StillDir = "production/qa/evidence/presentation";
    const string QueueKey = "PresentationRecorder.Queue";
    const string StillKey = "PresentationRecorder.StillsOnly";
    const string GameScene = "Scene_DescentGreybox";
    const string MenuScene = "Scene_MainMenu";
    const int Width = 1920, Height = 1080, Fps = 30;
    const float Warmup = 1.5f;       // 장면을 맞춘 뒤 노출·물결이 자리 잡을 때까지(녹화 전)
    const float GroundStick = 3f;    // 걸을 때 아래로 붙이는 속도(m/s) — 계단을 내려갈 때 뜨지 않게

    enum Kind { Menu, MenuStart, Path, Ending }

    /// <summary>클립 한 토막: 한 자리에서 시작해 점들을 따라 걷는다. 시점(좌우·위아래)은 시간에 따라 키값 사이를 부드럽게 옮긴다.</summary>
    class Seg
    {
        public Vector2[] pts;            // 지나갈 자리(x, z). 하나면 제자리
        public float[] yaw = { 0f };     // 좌우(도, 0 = 북쪽 +z, 90 = 동쪽 +x), 시간에 고르게 놓인 키
        public float[] pitch = { 0f };   // 위아래(도, 위가 +)
        public float seconds;
        public bool teleport = true;     // 첫 자리로 순간이동(아니면 지금 자리에서 걷기 시작)
        public System.Action onStart;    // 토막 시작 때 할 일(둘러본 곳 표시 등)
        public System.Action<Vector3> onTick; // 토막 동안 매 프레임(플레이어 자리)
        public bool hasLookAt;           // 참이면 lookFrom 이후 lookAt 점을 바라보도록 서서히 돌린다(멈춘 자리가 조금 달라도 정확히 본다)
        public Vector3 lookAt;
        public float lookFrom = 0.35f;
        public float floorY = float.NaN;
        public float[] lookWeights;       // 있으면 lookAt을 얼마나 바라볼지(0~1)를 시간 키로(없으면 lookFrom부터 서서히 1)  // 순간이동할 바닥 높이를 직접 정할 때(물길 안에서 데크로 옮기면 바닥 찾기가 빗나가 떨어졌다)
    }

    class Clip
    {
        public string name; public Kind kind = Kind.Path; public int room = -1; public float seconds;
        public Seg[] segs = new Seg[0];
        public string[] gazeOn = new string[0];   // 이 클립에서만 켜 둘 응시 대상
        public bool releaseOnFound;               // 응시 대상을 찾으면 카메라를 놓아 준다(엔딩)
    }

    static Vector2 V(float x, float z) => new Vector2(x, z);
    // 마지막 수영장 = 처음 수영장 + 이만큼(같은 모양으로 복사된 공간)
    static readonly Vector2 FinalOffset = new Vector2(28.15f, -197.28f);
    static Vector2 F(float x, float z) => V(x, z) + FinalOffset;

    static SealBehindPassage StairsSeal()
    {
        foreach (var s in Object.FindObjectsByType<SealBehindPassage>(FindObjectsInactive.Include)) if (s.name == "Seal_StairsToSame") return s;
        return null;
    }

    static RevealWhenExplored IntroGate()
    {
        foreach (var g in Object.FindObjectsByType<RevealWhenExplored>(FindObjectsInactive.Include)) if (g.order == 0) return g;
        return null;
    }

    static readonly Clip[] Clips =
    {
        new Clip { name = "01_menu", kind = Kind.Menu, seconds = 45f },
        new Clip { name = "02_start", kind = Kind.MenuStart, seconds = 22f },
        new Clip { name = "03_controls", seconds = 29f, segs = new[] {
            new Seg { teleport = false, seconds = 29f, pts = new[] { V(0f, 22f), V(-9f, 12f), V(-9f, -6f), V(-5f, -18f) },
                      yaw = new[] { 180f, 205f, 140f, 205f, 180f }, pitch = new[] { 0f, -6f, 0f, -3f, 0f } } } },
        new Clip { name = "04_rule_explore", seconds = 36f, segs = new[] {
            // 막힌 출구(가운데 통로 끝 벽)
            new Seg { seconds = 9f, pts = new[] { V(0f, -32f), V(0f, -50f) }, yaw = new[] { 180f, 180f, 176f }, pitch = new[] { 0f, 2f } },
            // 옆 공간(수로 홀) 둘러보기 — 둘러본 것으로 표시하면 출구가 화면 밖일 때 열린다
            new Seg { seconds = 14f, pts = new[] { V(20f, 0f), V(36f, 0f) }, yaw = new[] { 90f, 60f, 115f, 90f }, pitch = new[] { 0f, 4f, 0f },
                      onStart = () => { var g = IntroGate(); if (g != null) { g.MarkVisited("LagoonCourt"); g.MarkVisited("ChannelHall"); } } },
            // 돌아오면 열려 있는 출구
            new Seg { seconds = 13f, pts = new[] { V(0f, -36f), V(0f, -58f) }, yaw = new[] { 180f, 180f }, pitch = new[] { 0f, 2f } } } },
        // 수영장 홀: 홀을 걷다가(1토막) 화살표 표지판 4m 앞 빈 자리(기둥 사이, 계산으로 찾음)로 옮겨 표지판을 바라본다(응시 거리 6m 안이어야 반응).
        // 데크로 걸어가면 기둥에 걸려 멀리서 멈췄다. 두 토막 사이는 편집에서 컷.
        new Clip { name = "05_rule_gaze", room = 1, seconds = 28f, gazeOn = new[] { "Oddity_ArrowSign" }, segs = new[] {
            new Seg { seconds = 12f, pts = new[] { V(0f, -76f), V(-1f, -92f) }, yaw = new[] { 180f, 165f, 200f, 180f } },
            // 화살표는 '봤다가 고개를 돌린 사이 방향이 바뀌는' 이상한 점이다: 본다(0~2초) → 돌아본다(4~8초, 3초 넘게 안 보면 바뀐다) → 다시 본다(10초~, 1.5초 응시하면 반응)
            new Seg { seconds = 16f, floorY = 0f, pts = new[] { V(4.4f, -99.0f) }, yaw = new[] { 340f },
                      hasLookAt = true, lookAt = new Vector3(5.8f, 2.3f, -102.9f), lookWeights = new[] { 1f, 1f, 0f, 0f, 0f, 1f, 1f, 1f, 1f } } } },
        // 2026-11-28 다시 찍기(사용자 시범 영상 free_05: 왼쪽 → 가운데 → 오른쪽까지 한 바퀴). 앞으로 걸으며 훑고, 지나온 뒤쪽도 돌아본다.
        // 금 간 복도(동쪽으로 14m, 폭 6.6m): 왼쪽(북) → 오른쪽(남) 훑으며 걷기 → 뒤(서) 돌아보기 → 다시 앞
        new Clip { name = "07_crack", room = 2, seconds = 20f, segs = new[] {
            new Seg { seconds = 20f, pts = new[] { V(8.2f, -106.7f), V(14f, -106.7f) },
                      yaw = new[] { 90f, 40f, 40f, 90f, 140f, 140f, 200f, 260f, 260f, 180f, 100f, 90f }, pitch = new[] { 0f, 2f, 0f, -3f, 0f, 0f, 0f } } } },
        // 샤워실: 왼쪽 거울 → 정면 칸들 → 오른쪽 벤치, 걷다가 지나온 쪽(남)까지
        new Clip { name = "08_shower", room = 3, seconds = 20f, segs = new[] {
            new Seg { seconds = 20f, pts = new[] { V(9.5f, -101.5f), V(12f, -96.5f) },
                      yaw = new[] { 0f, -50f, -50f, 0f, 50f, 100f, 100f, 150f, 190f, 190f, 90f, 30f }, pitch = new[] { 0f, -3f, 0f, 0f, -4f, 0f } } } },
        // 노란 방: 문에 들어선 자리에서 방 전체(멀리 광대 포함)를 5초 → 걸으며 왼쪽(북) → 오른쪽(남) 훑기 → 지나온 쪽
        new Clip { name = "09_yellow", room = 4, seconds = 21f, segs = new[] {
            new Seg { seconds = 5f, pts = new[] { V(21.2f, -101.5f) }, yaw = new[] { 118f }, pitch = new[] { -2f } },
            new Seg { seconds = 16f, teleport = false, pts = new[] { V(21.2f, -101.5f), V(27.5f, -104f) },
                      yaw = new[] { 118f, 70f, 40f, 40f, 100f, 160f, 200f, 200f, 260f, 300f, 300f }, pitch = new[] { -2f, 0f, 0f, -3f, 0f } } } },
        Tour("10_corridor", 5, V(102f, -232f), V(118f, -232f), new[] { 90f, 86f, 94f, 90f }),
        Tour("11_living", 6, V(40.75f, -112.4f), V(45f, -114f), new[] { 90f, 120f, 155f, 130f }),
        new Clip { name = "12_dolls", room = 6, seconds = 17f, segs = new[] {
            new Seg { seconds = 17f, pts = new[] { V(-36f, -138.5f), V(-36f, -131.5f) }, yaw = new[] { 0f, -10f, 10f, 0f }, pitch = new[] { 0f, -3f, -3f } } } },
        // 파란 침실 복도: 들어서는 순간 문 너머에서 노크가 한 번 난다. 녹화가 시작된 뒤 들어서야 노크가 찍히므로
        // 처음 1.5초는 침실(복도 밖)에 서 있다가(편집에서 자른다) 복도로 옮겨 문 쪽으로 걷는다.
        // 파란 침실(2026-11-28 다시): 방 전체 분위기. 입구(북)에서 남쪽을 보고 들어와 왼쪽(동, 복도 입구) → 오른쪽(서) → 지나온 쪽(북)
        new Clip { name = "13_blue", room = 8, seconds = 20f, segs = new[] {
            new Seg { seconds = 20f, pts = new[] { V(40.8f, -126.4f), V(43f, -128.8f) },
                      yaw = new[] { 180f, 140f, 100f, 100f, 150f, 200f, 240f, 240f, 290f, 250f, 200f, 180f }, pitch = new[] { -3f, -5f, 0f, -4f, 0f, 2f, 0f } } } },
        new Clip { name = "13b_blue_corridor", room = 8, seconds = 18.5f, segs = new[] {
            new Seg { seconds = 1.5f, pts = new[] { V(44f, -130f) }, yaw = new[] { 70f } },
            new Seg { seconds = 17f, pts = new[] { V(50.2f, -134.7f), V(58f, -134.7f) }, yaw = new[] { 90f, 88f, 92f, 90f }, pitch = new[] { 0f, -2f, 0f } } } },
        new Clip { name = "14_computer", room = 9, seconds = 17f, segs = new[] {
            new Seg { seconds = 17f, pts = new[] { V(58f, -142f), V(58f, -154f) }, yaw = new[] { 180f, 150f, 210f, 180f }, pitch = new[] { 0f, 8f, 5f } } } },
        // 가라앉은 도시(2026-11-28 다시): 3초 앞으로 걸으며 훑다가 멈춰 큰 집들을 올려다본다(중압감) → 옆으로 훑으며 내려온다
        new Clip { name = "15_city", room = 10, seconds = 20f, segs = new[] {
            new Seg { seconds = 4f, pts = new[] { V(130f, -142.3f), V(130f, -146.5f) }, yaw = new[] { 150f, 175f, 205f }, pitch = new[] { 0f, 4f } },
            new Seg { seconds = 16f, teleport = false, pts = new[] { V(130f, -146.5f), V(130f, -148f) },
                      yaw = new[] { 205f, 200f, 195f, 195f, 175f, 150f, 135f, 135f, 160f }, pitch = new[] { 4f, 22f, 38f, 38f, 30f, 24f, 12f, 5f, 2f } } } },
        // 천사 방(2026-11-28 다시): 방 전체. 서쪽을 보고 들어와 왼쪽(남, 천사) → 정면 → 오른쪽(북) → 높은 천장의 눈들을 올려다보고 → 다시 가운데
        new Clip { name = "16_angel", room = 11, seconds = 20f, segs = new[] {
            new Seg { seconds = 20f, pts = new[] { V(36.3f, -133.4f), V(32f, -128.5f) },
                      yaw = new[] { 270f, 230f, 210f, 210f, 260f, 320f, 360f, 360f, 320f, 270f, 250f }, pitch = new[] { -4f, -3f, -2f, 0f, 10f, 22f, 22f, 8f, -2f } } } },
        new Clip { name = "17_stairs", room = 12, seconds = 18f, segs = new[] {
            new Seg { seconds = 18f, pts = new[] { V(28.15f, -147f), V(28.15f, -148f), V(28.15f, -160f) }, yaw = new[] { 180f, 180f, 180f }, pitch = new[] { 22f, 15f, 5f } } } },
        // 마지막 수영장(2026-11-28 다시): 하늘 계단 꼭대기에서 올라와 앞으로 → 등 뒤 통로가 닫히는 소리 → 뒤돌아 벽을 한 번 보고 → 다시 앞을 보고 걷는다.
        // 통로(z -173 근처)를 앞을 본 채 지나가면 그 순간 막히며 소리가 난다(SealBehindPassage).
        new Clip { name = "18_final", room = 13, seconds = 21f, segs = new[] {
            // 방 맞추기가 플레이어를 방 안에 세우는 순간 통로가 이미 막힌다 → 계단 꼭대기로 옮긴 뒤 다시 연다
            new Seg { seconds = 6f, pts = new[] { V(28.15f, -169f), V(28.15f, -177.5f) }, yaw = new[] { 180f, 180f }, pitch = new[] { 6f, 0f },
                      onStart = () => { var s = StairsSeal(); if (s != null) s.ResetSeal(); },
                      // 통로를 지나는 순간 닫는다(게임과 같은 판·소리). 녹화에선 스스로 닫히지 않았다.
                      onTick = p => { var s = StairsSeal(); if (s != null && !s.Sealed && s.DepthPastFace(p) >= 0.6f) s.Seal(); } },
            new Seg { seconds = 8f, teleport = false, pts = new[] { V(28.15f, -177.5f) }, yaw = new[] { 180f, 180f, 270f, 360f, 360f, 360f, 280f, 180f } },
            new Seg { seconds = 7f, teleport = false, pts = new[] { V(28.15f, -177.5f), V(28.15f, -186f) }, yaw = new[] { 180f, 172f, 188f, 180f }, pitch = new[] { 0f, -2f, 0f } } } },
        new Clip { name = "19_ending_vhs", kind = Kind.Ending, room = 13, seconds = 59f, gazeOn = new[] { "Mannequin_InTubeSpot" }, releaseOnFound = true, segs = new[] {
            // 2.5m 앞에서 마네킹 가슴을 정확히 본다(2026-11-28: 4m 앞에선 떠다니는 공이 시선을 가려 엔딩이 시작되지 않았다)
            new Seg { seconds = 59f, pts = new[] { V(27.34f, -246.5f) }, yaw = new[] { 180f }, pitch = new[] { -12f },
                      hasLookAt = true, lookAt = new Vector3(27.35f, 12.3f, -248.99f), lookFrom = 0f } } },
    };

    /// <summary>한 방을 천천히 걷는 투어 클립(17초).</summary>
    static Clip Tour(string name, int room, Vector2 from, Vector2 to, float[] yaw)
        => new Clip { name = name, room = room, seconds = 17f, segs = new[] { new Seg { seconds = 17f, pts = new[] { from, to }, yaw = yaw, pitch = new[] { 0f, -2f, 0f } } } };

    static readonly string[] TourNames = { "07_crack", "08_shower", "09_yellow", "10_corridor", "11_living", "12_dolls", "13_blue", "13b_blue_corridor", "14_computer", "15_city", "16_angel", "17_stairs", "18_final" };

    static PresentationRecorder() { EditorApplication.playModeStateChanged += OnPlayMode; }

    [MenuItem("DEPTH 5m/Presentation/Record All")]
    static void RecordAll() => Begin(System.Array.ConvertAll(Clips, c => c.name), false);
    [MenuItem("DEPTH 5m/Presentation/Record Menu And Intro")]
    static void RecordIntro() => Begin(new[] { "01_menu", "02_start", "03_controls", "04_rule_explore", "05_rule_gaze" }, false);
    [MenuItem("DEPTH 5m/Presentation/Record Tour Only")]
    static void RecordTour() => Begin(TourNames, false);
    [MenuItem("DEPTH 5m/Presentation/Record Ending Only")]
    static void RecordEnding() => Begin(new[] { "19_ending_vhs" }, false);
    /// <summary>2026-11-28 사용자 피드백으로 다시 찍는 클립(카메라 워킹·클릭 소리·화질).</summary>
    public static readonly string[] Retake1128 = { "07_crack", "08_shower", "09_yellow", "13_blue", "13b_blue_corridor", "15_city", "16_angel", "18_final", "19_ending_vhs" };
    [MenuItem("DEPTH 5m/Presentation/Record Retakes 1128")]
    static void RecordRetakes() => Begin(Retake1128, false);
    [MenuItem("DEPTH 5m/Presentation/Preview Tour First Frames")]
    static void PreviewTour() => Begin(TourNames, true);

    /// <summary>이름 목록(쉼표)으로 촬영을 시작한다. 스크립트에서 부를 때 쓴다.</summary>
    public static void Begin(string[] names, bool stillsOnly)
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[PresentationRecorder] Play를 멈춘 뒤 다시 실행하세요."); return; }
        SessionState.SetString(QueueKey, string.Join(",", names));
        SessionState.SetBool(StillKey, stillsOnly);
        EditorApplication.isPlaying = true; // Play는 메인 메뉴부터(PlayFromMainMenu). 필요하면 본편 씬으로 옮긴다.
    }

    static Runner runner;

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode && !string.IsNullOrEmpty(SessionState.GetString(QueueKey, "")))
        {
            var names = SessionState.GetString(QueueKey, "").Split(',');
            bool stills = SessionState.GetBool(StillKey, false);
            SessionState.EraseString(QueueKey);
            var list = new List<Clip>();
            foreach (var n in names) foreach (var c in Clips) if (c.name == n) list.Add(c);
            runner = new Runner(list, stills);
            EditorApplication.update += Tick;
        }
        else if (s == PlayModeStateChange.ExitingPlayMode && runner != null)
        {
            runner.Abort();
            runner = null;
            EditorApplication.update -= Tick;
        }
    }

    static void Tick()
    {
        if (runner == null) { EditorApplication.update -= Tick; return; }
        if (!runner.Step())
        {
            runner.Abort();
            runner = null;
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }
    }

    // ---- 실행기 --------------------------------------------------------------------------
    class Runner
    {
        readonly List<Clip> clips; readonly bool stillsOnly;
        int index; int phase; float phaseStart; int segIndex; float segStart;
        RecorderController recorder;
        PlayerController pc; CharacterController cc; Camera cam;
        Vector3 introPos; Quaternion introRot;
        string savedGame; bool saveTaken;
        readonly List<Behaviour> disabled = new List<Behaviour>();
        int waitFrames;
        GazeTarget releaseGaze; bool released; float foundAt = -1f;
        int menuStep;

        public Runner(List<Clip> clips, bool stillsOnly) { this.clips = clips; this.stillsOnly = stillsOnly; }

        Clip Cur => clips[index];

        public bool Step()
        {
            if (!saveTaken) { savedGame = PlayerPrefs.HasKey("save.slot0") ? PlayerPrefs.GetString("save.slot0") : null; saveTaken = true; }
            if (index >= clips.Count) { Debug.Log("[PresentationRecorder] 완료"); return false; }
            var clip = Cur;
            switch (phase)
            {
                case 0: // 알맞은 씬으로
                {
                    string want = clip.kind == Kind.Menu || clip.kind == Kind.MenuStart ? MenuScene : GameScene;
                    bool continuing = clip.segs.Length > 0 && !clip.segs[0].teleport && clip.room < 0; // 앞 클립에서 이어 찍기(03)
                    if (SceneManager.GetActiveScene().name != want && !continuing) { SceneManager.LoadScene(want); waitFrames = 30; phase = 1; return true; }
                    waitFrames = 5; phase = 1; return true;
                }
                case 1: // 씬이 자리 잡을 때까지
                    if (--waitFrames > 0) return true;
                    if (!Setup(clip)) { index++; phase = 0; return true; }
                    phase = 2; phaseStart = Time.time; return true;
                case 2: // 준비(노출이 자리 잡게)
                    Drive(clip, 0f);
                    if (Time.time - phaseStart < Warmup) return true;
                    Directory.CreateDirectory(StillDir);
                    ScreenCapture.CaptureScreenshot($"{StillDir}/{clip.name}.png");
                    if (stillsOnly) { phase = 4; phaseStart = Time.time; return true; }
                    StartRecording(clip);
                    phase = 3; phaseStart = Time.time; segIndex = -1; return true;
                case 3: // 녹화 중
                {
                    float t = Time.time - phaseStart;
                    Drive(clip, t);
                    if (t < clip.seconds) return true;
                    StopRecording(clip);
                    Cleanup();
                    index++; phase = 0; return true;
                }
                case 4: // 정지 화면만: 저장될 때까지 잠깐
                    if (Time.time - phaseStart < 0.3f) return true;
                    Cleanup(); index++; phase = 0; return true;
            }
            return true;
        }

        bool Setup(Clip clip)
        {
            menuStep = 0; released = false; foundAt = -1f; releaseGaze = null;
            if (clip.kind == Kind.Menu || clip.kind == Kind.MenuStart) return true;
            pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc == null) { Debug.LogError($"[PresentationRecorder] {clip.name}: PlayerController 없음"); return false; }
            cam = pc.cameraTransform != null ? pc.cameraTransform.GetComponent<Camera>() : Camera.main;
            cc = pc.GetComponent<CharacterController>();
            if (introPos == Vector3.zero) { introPos = new Vector3(0f, 0f, 22f); introRot = Quaternion.Euler(0f, 180f, 0f); }
            if (clip.room >= 0) RoomRoute.Restore(clip.room, pc.transform, introPos, introRot);
            // 스포 방지: 응시 판정은 이 클립 대상만, 인형 이동·계단 되돌리기는 끈다
            foreach (var g in Object.FindObjectsByType<GazeTarget>(FindObjectsInactive.Include))
            {
                bool keep = System.Array.IndexOf(clip.gazeOn, g.name) >= 0;
                if (!keep) Disable(g); else if (clip.releaseOnFound) releaseGaze = g;
            }
            foreach (var d in Object.FindObjectsByType<DollStepper>(FindObjectsInactive.Include)) Disable(d);
            foreach (var st in Object.FindObjectsByType<StairsTreadmill>(FindObjectsInactive.Include)) Disable(st);
            if (pc.enabled) pc.enabled = false;
            if (clip.room >= 1) HideIntroText();
            segIndex = -1;
            return true;
        }

        /// <summary>방 투어에는 첫 장면 글자(혼잣말 자막, 오른쪽 위 목표 안내)가 남지 않게 끈다. 씬을 새로 열면 다시 나온다.</summary>
        void HideIntroText()
        {
            // 첫 장면 연출(검은 화면 → 밝아짐 → 혼잣말 → 목표 안내)이 진행 중이면 멈추고 화면을 밝힌다(첫 투어 클립이 까맣게 찍혔다)
            foreach (var m in Object.FindObjectsByType<IntroMonologue>(FindObjectsInactive.Include)) m.StopAllCoroutines();
            foreach (var f in Object.FindObjectsByType<ScreenFader>(FindObjectsInactive.Include))
                if (f.fadeImage != null) { var c = f.fadeImage.color; c.a = 0f; f.fadeImage.color = c; }
            foreach (var tx in Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude))
            {
                if (tx.name == "ObjectiveHint" || tx.text.Contains("Where") || tx.text.Contains("이상현상"))
                    tx.gameObject.SetActive(false);
            }
        }

        void Disable(Behaviour b) { if (b != null && b.enabled) { b.enabled = false; disabled.Add(b); } }

        void Cleanup()
        {
            foreach (var b in disabled) if (b != null) b.enabled = true;
            disabled.Clear();
        }

        // ---- 움직이기 --------------------------------------------------------------------
        void Drive(Clip clip, float t)
        {
            if (clip.kind == Kind.Menu) { DriveMenu(t); return; }
            if (clip.kind == Kind.MenuStart) { if (t > 2f && menuStep == 0) { PressStart(); menuStep = 1; } return; }
            if (clip.releaseOnFound && releaseGaze != null && releaseGaze.Found)
            {
                if (!released) { released = true; foundAt = t; Debug.Log($"[PresentationRecorder] {clip.name}: 찾음(엔딩 시작) {t:F2}초"); }
                return; // 엔딩 연출이 카메라를 맡는다
            }
            if (pc == null) return;
            if (pc.enabled) pc.enabled = false; // 방 맞추기가 다시 켜도
            // 지금 토막
            float acc = 0f; int si = 0;
            for (; si < clip.segs.Length - 1 && t >= acc + clip.segs[si].seconds; si++) acc += clip.segs[si].seconds;
            var seg = clip.segs[si];
            float u = Mathf.Clamp01((t - acc) / Mathf.Max(0.01f, seg.seconds));
            if (si != segIndex)
            {
                segIndex = si;
                if (seg.teleport) Place(seg.pts[0], Yaw(seg, 0f), seg.floorY);
                seg.onStart?.Invoke();
            }
            seg.onTick?.Invoke(pc.transform.position);
            // 자리: 길이 따라 부드럽게(처음·끝은 천천히)
            Vector2 target = PointAt(seg.pts, Ease(u));
            Vector3 now = pc.transform.position;
            Vector3 delta = new Vector3(target.x - now.x, -GroundStick * Time.deltaTime, target.y - now.z);
            if (cc != null && cc.enabled) cc.Move(delta); else pc.transform.position += new Vector3(delta.x, 0f, delta.z);
            float yawNow = Yaw(seg, u), pitchNow = Key(seg.pitch, u);
            if (seg.hasLookAt)
            {
                Vector3 to = seg.lookAt - cam.transform.position;
                float wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float wantPitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                float w = seg.lookWeights != null ? Mathf.Clamp01(Key(seg.lookWeights, u)) : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(seg.lookFrom, seg.lookFrom + 0.3f, u));
                yawNow = Mathf.LerpAngle(yawNow, wantYaw, w);
                pitchNow = Mathf.Lerp(pitchNow, wantPitch, w);
            }
            pc.transform.rotation = Quaternion.Euler(0f, yawNow, 0f);
            cam.transform.localRotation = Quaternion.Euler(-pitchNow, 0f, 0f);
            if (released == false && clip.name == "05_rule_gaze" && foundAt < 0f)
                foreach (var g in Object.FindObjectsByType<GazeTarget>(FindObjectsInactive.Exclude))
                    if (g.name == "Oddity_ArrowSign" && g.Found) { foundAt = t; Debug.Log($"[PresentationRecorder] 05_rule_gaze: 화살표를 찾음 {t:F2}초(편집: 이 앞에서 자른다)"); }
        }

        void Place(Vector2 xz, float yaw, float floorY = float.NaN)
        {
            float y = float.IsNaN(floorY) ? pc.transform.position.y : floorY;
            // 허리 높이에서 아래로(4m 위에서 쏘면 천장 위에 올라섰다)
            if (float.IsNaN(floorY) && Physics.Raycast(new Vector3(xz.x, y + 1.2f, xz.y), Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            if (cc != null) cc.enabled = false;
            pc.transform.SetPositionAndRotation(new Vector3(xz.x, y + 0.05f, xz.y), Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
        }

        static float Ease(float u) => u * u * u * (u * (u * 6f - 15f) + 10f); // 부드러운 시작·끝

        static float Yaw(Seg s, float u) => Key(s.yaw, u, true);

        /// <summary>
        /// 시간에 고르게 놓인 키값을 하나의 부드러운 곡선으로 잇는다(각도면 키마다 짧은 쪽으로 이어 붙인다).
        /// 2026-11-28: 키마다 멈췄다 가는 방식(SmoothStep)이라 팬이 끊겨 보였다 → 단조 3차 곡선(키를 지나칠 때 멈추지 않고, 넘치지 않는다).
        /// 같은 값을 연달아 두면 그동안 멈춰 있다. 처음과 끝은 천천히.
        /// </summary>
        static float Key(float[] k, float u, bool angle = false)
        {
            if (k == null || k.Length == 0) return 0f;
            if (k.Length == 1) return k[0];
            int n = k.Length;
            var v = new float[n];
            v[0] = k[0];
            for (int j = 1; j < n; j++) v[j] = angle ? v[j - 1] + Mathf.DeltaAngle(v[j - 1], k[j]) : k[j];
            // 기울기(단조 3차, Fritsch–Carlson)
            var d = new float[n - 1];
            for (int j = 0; j < n - 1; j++) d[j] = v[j + 1] - v[j];
            var m = new float[n];
            for (int j = 1; j < n - 1; j++) m[j] = d[j - 1] * d[j] <= 0f ? 0f : (d[j - 1] + d[j]) * 0.5f;
            for (int j = 0; j < n - 1; j++)
            {
                if (Mathf.Abs(d[j]) < 1e-5f) { m[j] = 0f; m[j + 1] = 0f; continue; }
                float a = m[j] / d[j], b = m[j + 1] / d[j], s = a * a + b * b;
                if (s > 9f) { float t3 = 3f / Mathf.Sqrt(s); m[j] = t3 * a * d[j]; m[j + 1] = t3 * b * d[j]; }
            }
            float f = Mathf.Clamp01(u) * (n - 1);
            int i = Mathf.Min(n - 2, Mathf.FloorToInt(f));
            float t = f - i, t2 = t * t, tt3 = t2 * t;
            return (2f * tt3 - 3f * t2 + 1f) * v[i] + (tt3 - 2f * t2 + t) * m[i] + (-2f * tt3 + 3f * t2) * v[i + 1] + (tt3 - t2) * m[i + 1];
        }

        /// <summary>꺾은선 위에서 길이 비율 s(0~1)인 자리.</summary>
        static Vector2 PointAt(Vector2[] p, float s)
        {
            if (p.Length == 1) return p[0];
            float total = 0f; for (int i = 1; i < p.Length; i++) total += Vector2.Distance(p[i - 1], p[i]);
            float d = s * total;
            for (int i = 1; i < p.Length; i++)
            {
                float l = Vector2.Distance(p[i - 1], p[i]);
                if (d <= l || i == p.Length - 1) return Vector2.Lerp(p[i - 1], p[i], l <= 0f ? 1f : Mathf.Clamp01(d / l));
                d -= l;
            }
            return p[p.Length - 1];
        }

        // ---- 메인 메뉴 ------------------------------------------------------------------
        MenuController Menu()
        {
            foreach (var m in Object.FindObjectsByType<MenuController>(FindObjectsInactive.Include)) if (m.mode == MenuMode.Main) return m;
            return null;
        }

        /// <summary>메뉴 클립: 가만히(배경 영상) → 항목에 하나씩 마우스를 올림 → 설정 열기 → 닫기 → 가만히.</summary>
        void DriveMenu(float t)
        {
            var m = Menu(); if (m == null || m.Refs == null) return;
            var r = m.Refs;
            var seq = new (float at, System.Action act)[]
            {
                (10f, () => Hover(r.primaryButton, true)), (12.5f, () => Hover(r.primaryButton, false)),
                (12.5f, () => Hover(r.continueButton, true)), (15f, () => Hover(r.continueButton, false)),
                (15f, () => Hover(r.settingsButton, true)), (17.5f, () => Hover(r.settingsButton, false)),
                (17.5f, () => Hover(r.quitButton, true)), (20f, () => Hover(r.quitButton, false)),
                (22f, () => Hover(r.settingsButton, true)), (23f, () => r.settingsButton.onClick.Invoke()), (23.5f, () => Hover(r.settingsButton, false)),
                (33f, () => r.settingsButton.onClick.Invoke()),
            };
            while (menuStep < seq.Length && t >= seq[menuStep].at) { seq[menuStep].act(); menuStep++; }
        }

        static void Hover(UnityEngine.UI.Button b, bool on)
        {
            if (b == null) return;
            var es = EventSystem.current; if (es == null) return;
            var ev = new PointerEventData(es);
            if (on) ExecuteEvents.Execute(b.gameObject, ev, ExecuteEvents.pointerEnterHandler);
            else ExecuteEvents.Execute(b.gameObject, ev, ExecuteEvents.pointerExitHandler);
        }

        void PressStart()
        {
            var m = Menu(); if (m == null) return;
            Hover(m.Refs.primaryButton, true);
            m.Refs.primaryButton.onClick.Invoke();
        }

        // ---- 녹화 -----------------------------------------------------------------------
        void StartRecording(Clip clip)
        {
            Directory.CreateDirectory(OutDir);
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Presentation";
            movie.Enabled = true;
            // 화질: "High" 프리셋은 약 8Mbps라 노이즈 많은 화면(파란 방·VHS)이 장면 바뀔 때 뭉개졌다(2026-11-28) → 60Mbps, 키프레임 0.5초마다
            movie.EncoderSettings = new CoreEncoderSettings { Codec = CoreEncoderSettings.OutputCodec.MP4, EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.Custom, TargetBitRate = 60f, GopSize = 15, KeyframeDistance = 15 };
            movie.CaptureAudio = true;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = Width, OutputHeight = Height };
            movie.OutputFile = $"{OutDir}/{clip.name}";
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = Fps;
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.CapFrameRate = true;
            RecorderOptions.VerboseMode = false;
            recorder = new RecorderController(settings);
            recorder.PrepareRecording();
            recorder.StartRecording();
            Debug.Log($"[PresentationRecorder] 녹화 시작 {clip.name} ({clip.seconds}s)");
        }

        void StopRecording(Clip clip)
        {
            if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
            recorder = null;
            Debug.Log($"[PresentationRecorder] 녹화 끝 {clip.name}" + (foundAt >= 0f ? $" (찾음 {foundAt:F2}초)" : ""));
        }

        public void Abort()
        {
            if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
            recorder = null;
            Cleanup();
            if (saveTaken)
            {
                if (savedGame == null) PlayerPrefs.DeleteKey("save.slot0"); else PlayerPrefs.SetString("save.slot0", savedGame);
                PlayerPrefs.Save();
            }
        }
    }
}
