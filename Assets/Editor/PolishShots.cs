using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 그래픽 다듬기(2026-11-30) 전후 비교 사진. Play 중에 부른다: 플레이어·응시·첫 장면·일시정지를 멈추고
/// 카메라를 정한 자리마다 옮겨 빛이 자리 잡을 때까지(90프레임) 기다린 뒤 찍는다. 끝나면 폴더에 done.txt.
/// </summary>
public static class PolishShots
{
    /// <summary>찍을 자리: 이름, 눈 위치, 바라볼 점.</summary>
    public struct Shot { public string name; public Vector3 eye, look; public Shot(string n, Vector3 e, Vector3 l) { name = n; eye = e; look = l; } }

    /// <summary>처음 수영장(인트로) 비교 자리.</summary>
    public static readonly Shot[] Intro =
    {
        new Shot("intro_A_start", new Vector3(0f, 1.6f, 22f), new Vector3(0f, 1.5f, 0f)),
        new Shot("intro_B_eastwall", new Vector3(-14f, 1.6f, 12f), new Vector3(21.7f, 6f, -6f)),
        new Shot("intro_C_wallclose", new Vector3(14f, 1.6f, -12f), new Vector3(21.7f, 3.5f, -17f)),
        new Shot("intro_D_back", new Vector3(0f, 1.6f, -18f), new Vector3(0f, 4f, 27.7f)),
    };

    /// <summary>노란 방 비교 자리(방 x 20.15~36.15, z -114.4~-98.4, 높이 3m).</summary>
    public static readonly Shot[] Yellow =
    {
        new Shot("yellow_A_entry", new Vector3(21.2f, 1.6f, -101.5f), new Vector3(31f, 1.2f, -108f)),
        new Shot("yellow_B_center", new Vector3(28.15f, 1.6f, -104f), new Vector3(28.15f, 1.3f, -114f)),
        new Shot("yellow_C_corner", new Vector3(34.8f, 1.6f, -113f), new Vector3(22f, 1.5f, -100f)),
        new Shot("yellow_D_ceiling", new Vector3(24f, 1.6f, -108f), new Vector3(33f, 2.9f, -104f)),
    };

    /// <summary>파란 침실(x 38.75~49, z -136~-124.3)·파란 복도(z -134.7) 비교 자리.</summary>
    public static readonly Shot[] Blue =
    {
        new Shot("blue_A_bedroom", new Vector3(40.6f, 1.6f, -125.2f), new Vector3(45f, 0.7f, -131.5f)),
        new Shot("blue_B_bedroom_back", new Vector3(47.5f, 1.6f, -134.5f), new Vector3(40f, 1.4f, -126f)),
        new Shot("blue_C_corridor", new Vector3(49.8f, 1.5f, -134.7f), new Vector3(64f, 1.1f, -134.7f)),
        new Shot("blue_D_corridor_wall", new Vector3(53f, 1.6f, -134.7f), new Vector3(58f, 1.3f, -133.8f)),
    };

    /// <summary>하늘 계단(x 22.15~34.15, z -172.7~-144.8; 계단은 z -148에서 -172로 오르며 높이 0→14m, 아래는 선반 수직굴).</summary>
    public static readonly Shot[] Sky =
    {
        new Shot("sky_A_entry", new Vector3(28.15f, 1.7f, -146.5f), new Vector3(28.15f, 3.5f, -165f)),
        new Shot("sky_B_midstairs", new Vector3(28.15f, 6.0f, -157.5f), new Vector3(28.15f, 11f, -172f)),
        new Shot("sky_C_down_shaft", new Vector3(29.3f, 8.0f, -160.5f), new Vector3(32f, -12f, -158f)),
        new Shot("sky_D_back", new Vector3(28.15f, 13.5f, -169.5f), new Vector3(28.15f, 4f, -146f)),
        // 들어와서 정면(살짝 아래) — 선반이 보이지 않아야 한다 / 계단 중간에서 옆 아래로 내려다보기 — 선반과 검은 안개
        new Shot("sky_E_entry_level", new Vector3(28.15f, 1.7f, -146.2f), new Vector3(28.15f, 0.2f, -172f)),
        new Shot("sky_F_look_down", new Vector3(28.15f, 7.0f, -159f), new Vector3(24.5f, -12f, -160f)),
    };

    /// <summary>Play 중에 찍기 시작한다. dir 아래에 prefix_이름.png.</summary>
    public static void Run(Shot[] shots, string dir, string prefix)
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[PolishShots] Play 중에만"); return; }
        Directory.CreateDirectory(dir);
        if (File.Exists(Path.Combine(dir, "done.txt"))) File.Delete(Path.Combine(dir, "done.txt"));
        var pc = Object.FindAnyObjectByType<PlayerController>();
        if (pc != null) { pc.enabled = false; var cc = pc.GetComponent<CharacterController>(); if (cc) cc.enabled = false; }
        foreach (var im in Object.FindObjectsByType<IntroMonologue>()) { im.StopAllCoroutines(); im.enabled = false; }
        foreach (var g in Object.FindObjectsByType<GazeTarget>()) g.enabled = false;
        var fader = Object.FindAnyObjectByType<ScreenFader>();
        if (fader != null) { var c = fader.fadeImage.color; c.a = 0f; fader.fadeImage.color = c; }
        foreach (var n in new[] { "IntroSubtitle", "ObjectiveHint" }) { var o = GameObject.Find(n); if (o) Object.Destroy(o); }
        var cam = Camera.main.transform;
        cam.SetParent(null, true);
        var host = Object.FindAnyObjectByType<GameAudio>() as MonoBehaviour ?? pc;
        host.StartCoroutine(Tour(shots, cam, Path.GetFullPath(dir), prefix));
    }

    static IEnumerator Tour(Shot[] shots, Transform cam, string dir, string prefix)
    {
        foreach (var s in shots)
        {
            for (int f = 0; f < 90; f++)
            {
                cam.SetPositionAndRotation(s.eye, Quaternion.LookRotation(s.look - s.eye));
                HidePause();
                yield return null;
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{prefix}_{s.name}.png"));
            yield return null; yield return null;
        }
        File.WriteAllText(Path.Combine(dir, "done.txt"), shots.Length.ToString());
    }

    /// <summary>
    /// 하늘 계단 오르기 시험(Play 중): 플레이어를 아래 발판에 두고 문 쪽을 보며 한 프레임 5cm씩 경사를 따라 올린다.
    /// 앞으로 간 거리, 문까지 거리, 화면에 켜진 계단 칸 수를 적어 path에 남긴다(마지막 줄 "done").
    /// </summary>
    public static void ClimbTest(string path)
    {
        var pc = Object.FindAnyObjectByType<PlayerController>();
        var cc = pc.GetComponent<CharacterController>();
        pc.enabled = false;
        foreach (var im in Object.FindObjectsByType<IntroMonologue>()) { im.StopAllCoroutines(); im.enabled = false; }
        var host = Object.FindAnyObjectByType<GameAudio>() as MonoBehaviour ?? pc;
        host.StartCoroutine(Climb(pc.transform, cc, path));
    }

    static IEnumerator Climb(Transform p, CharacterController cc, string path)
    {
        var sb = new System.Text.StringBuilder();
        var tm = Object.FindAnyObjectByType<StairsTreadmill>();
        cc.enabled = false; p.SetPositionAndRotation(new Vector3(28.15f, 1.0f, -148.5f), Quaternion.LookRotation(Vector3.back)); cc.enabled = true;
        var cam = Camera.main.transform; cam.localRotation = Quaternion.identity;
        for (int f = 0; f < 10; f++) { HidePause(); yield return null; }
        float walked = 0f;
        for (int f = 0; f < 900 && p.position.z > -181f; f++)   // 꼭대기를 지나 마지막 수영장 안까지
        {
            cc.Move(new Vector3(0f, 0f, -0.05f));   // 앞으로 걷기(경사·턱은 컨트롤러가 오른다)
            cc.Move(Vector3.down * 0.1f);           // 중력: 발판에 붙인다
            walked += 0.05f;
            HidePause();
            yield return null;
            if (f % 60 == 0)
            {
                int on = 0; foreach (var r in tm.steps) if (r.enabled) on++;
                sb.AppendLine($"walked={walked:F2} pz={p.position.z:F2} py={p.position.y:F2} doorDist={tm.door.center.z - p.position.z:F2} stepsOn={on}");
            }
        }
        for (int f = 0; f < 10; f++) yield return null;
        var shiftField = typeof(StairsTreadmill).GetField("shift", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        int angelOn = 0; foreach (var r in tm.hideWhileBack) if (r != null && r.enabled) angelOn++;
        sb.AppendLine($"end walked={walked:F2} pz={p.position.z:F2} py={p.position.y:F2} shift={shiftField.GetValue(tm)} angelOn={angelOn}/{tm.hideWhileBack.Length} sealClosed={(tm.leaveSeal != null && tm.leaveSeal.activeInHierarchy)}");
        sb.AppendLine("done");
        File.WriteAllText(path, sb.ToString());
    }

    // 창이 포커스를 잃으면 일시정지 메뉴가 열려 화면을 어둡게 덮는다 → 찍는 동안 감춘다
    static void HidePause()
    {
        foreach (var mc in Object.FindObjectsByType<MenuController>())
            if (mc.mode == MenuMode.Pause && mc.Refs != null && mc.Refs.root.gameObject.activeSelf) { mc.Refs.root.gameObject.SetActive(false); Time.timeScale = 1f; }
    }
}
