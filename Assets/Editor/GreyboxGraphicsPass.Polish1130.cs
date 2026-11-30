using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// 2026-11-30 그래픽 다듬기 1단계: 처음 수영장(인트로).
// 방마다 비교 사진(production/qa/evidence/graphics-survey-2026-11-30)에서 인트로의 16m 흰 벽이 무늬 없이 매끈해
// 햇빛 아래 커튼처럼 밋밋했다. 벽 재질(Env_Court_Wall)은 인트로·마지막 수영장·수영장 홀 입구 벽·인트로 출구가 함께 쓴다.
// → 이음매 없는 회반죽 텍스처(색 + 노멀)를 코드로 만들어, UV 대신 월드 좌표(삼면 투영)로 입힌다. 상자 크기가 달라도 무늬 크기가 같다.
public static partial class GreyboxGraphicsPass
{
    const string PlasterAlbedoPath = "Assets/Textures/Greybox/GB_Court_Plaster_Albedo.png";
    const string PlasterNormalPath = "Assets/Textures/Greybox/GB_Court_Plaster_Normal.png";
    const string CourtWallMatPath = "Assets/Materials/Env/Env_Court_Wall.mat";
    const int PlasterSize = 1024;
    const int PlasterSeed = 1130;
    const float PlasterTileMeters = 3f;     // 텍스처 한 장이 덮는 벽 길이
    const float PlasterNormalScale = 0.7f;
    static readonly Color CourtWallTint = new Color(0.93f, 0.92f, 0.90f); // 원래 0.96 — 해 든 면이 하얗게 날아가 조금 낮춤

    [MenuItem("DEPTH 5m/Polish/Intro Pool")]
    public static void ApplyPolishIntroMenu()
    {
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ApplyPolishIntro();
        Debug.Log("[Polish] 처음 수영장 다듬기 완료");
    }

    static void ApplyPolishIntro()
    {
        MakePlasterTextures();
        var m = AssetDatabase.LoadAssetAtPath<Material>(CourtWallMatPath);
        if (m == null) { Debug.LogWarning("[Polish] 벽 재질 없음"); return; }
        m.SetColor("_BaseColor", CourtWallTint);
        m.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PlasterAlbedoPath));
        m.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PlasterNormalPath));
        m.SetFloat("_NormalScale", PlasterNormalScale);
        m.SetFloat("_UVBase", 5f);                       // 5 = Triplanar(월드 좌표)
        m.SetFloat("_TexWorldScale", 1f / PlasterTileMeters);
        m.SetFloat("_Smoothness", 0.12f);
        ValidateHdMaterial(m);
        EditorUtility.SetDirty(m);

        // 대비·그늘: 전역은 SSAO 꺼짐·대비 -8·채도 -22라, 흰 벽 중정에서는 벽 밑·기둥 사이 그늘이 하나도 없어 평평했다.
        // 인트로·마지막 수영장 전용 볼륨에만 SSAO를 켜고 대비를 조금 되돌린다(다른 방 분위기는 그대로).
        var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(IntroProfilePath);
        if (prof != null)
        {
            if (!prof.TryGet<ScreenSpaceAmbientOcclusion>(out var ao)) ao = Persist(prof, prof.Add<ScreenSpaceAmbientOcclusion>(false));
            ao.active = true;
            ao.intensity.Override(IntroAoIntensity);
            ao.radius.Override(IntroAoRadius);
            ao.directLightingStrength.Override(0.35f);
            if (!prof.TryGet<ColorAdjustments>(out var ca)) ca = Persist(prof, prof.Add<ColorAdjustments>(false));
            ca.active = true;
            ca.contrast.Override(IntroContrast);
            ca.saturation.Override(IntroSaturation);
            EditorUtility.SetDirty(prof);
        }
        else Debug.LogWarning("[Polish] 인트로 볼륨 프로필 없음");
        AssetDatabase.SaveAssets();

        // 벽 아래 타일 띠: 16m 흰 벽에 위아래 구분이 없어 눈이 쉴 곳이 없었다 → 아래 1.2m를 수영장 타일로 두르고 위에 얇은 턱.
        foreach (var root in CourtRoots) BuildWallTileBand(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static readonly string[] CourtRoots = { "Environment", "GB_05_SameIntro" }; // 처음 수영장, 마지막 수영장(같은 모양)
    const string WallTileMatPath = "Assets/Materials/Greybox/GB_Court_WallTile.mat";
    const string WallTrimMatPath = "Assets/Materials/Greybox/GB_Court_WallTrim.mat";
    const string WallBandGroup = "Polish_WallTileBand";
    const float WallBandHeight = 1.2f, WallBandThick = 0.04f;
    const float WallTrimHeight = 0.06f, WallTrimDepth = 0.09f;
    const float WallTileMeters = 0.2f;   // 타일 한 칸(텍스처 한 장 = 2x2칸)
    static readonly Color WallTileColor = new Color(0.72f, 0.87f, 0.89f);

    static Material WallTileMat()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(WallTileMatPath);
        if (m == null)
        {
            m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Env/Env_Court_PoolTile.mat"));
            AssetDatabase.CreateAsset(m, WallTileMatPath);
        }
        m.SetColor("_BaseColor", WallTileColor);
        m.SetFloat("_UVBase", 5f);
        m.SetFloat("_TexWorldScale", 1f / (WallTileMeters * 2f));
        m.SetFloat("_Smoothness", 0.62f); // 유약 바른 타일: 하늘·벽이 살짝 비친다
        ValidateHdMaterial(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material WallTrimMat()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(WallTrimMatPath);
        if (m == null)
        {
            m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Env/Env_Court_Deck.mat"));
            AssetDatabase.CreateAsset(m, WallTrimMatPath);
        }
        m.SetTexture("_BaseColorMap", null);
        m.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.80f));
        m.SetFloat("_Smoothness", 0.3f);
        ValidateHdMaterial(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>
    /// 중정 네 벽(Wall_North/South/East/West) 안쪽 면 아래에 타일 띠를 붙인다. 문(아치 구멍)은 벽 안쪽에서 바깥으로 쏴서
    /// 맞지 않는 곳으로 찾아 띄운다. 기둥은 띠가 기둥 안으로 들어가 가려진다. 다시 돌리면 예전 띠를 지우고 새로 만든다.
    /// </summary>
    static void BuildWallTileBand(string rootName)
    {
        var root = GameObject.Find(rootName);
        if (root == null) { Debug.LogWarning("[Polish] 없음: " + rootName); return; }
        var old = root.transform.Find(WallBandGroup);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject(WallBandGroup).transform;
        group.SetParent(root.transform, false);
        var tile = WallTileMat(); var trim = WallTrimMat();

        var walls = new System.Collections.Generic.List<Renderer>();
        foreach (var n in new[] { "Wall_North", "Wall_South", "Wall_East", "Wall_West" })
        {
            Transform t = null; // 마지막 수영장은 벽이 한 단계 아래에 있다 → 아래 전체에서 이름으로 찾는다
            foreach (var c in root.GetComponentsInChildren<Transform>(true)) if (c.name == n) { t = c; break; }
            if (t != null && t.TryGetComponent<Renderer>(out var r)) walls.Add(r);
        }
        if (walls.Count != 4) { Debug.LogWarning($"[Polish] {rootName} 벽 {walls.Count}개"); }
        var center = Vector3.zero; foreach (var r in walls) center += r.bounds.center; center /= Mathf.Max(1, walls.Count);
        Physics.SyncTransforms();

        int pieces = 0;
        foreach (var r in walls)
        {
            var b = r.bounds;
            bool alongX = b.size.x > b.size.z;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            Vector3 inward = alongX ? new Vector3(0, 0, Mathf.Sign(center.z - b.center.z)) : new Vector3(Mathf.Sign(center.x - b.center.x), 0, 0);
            float half = alongX ? b.size.z / 2f : b.size.x / 2f;
            Vector3 face = b.center + inward * half; face.y = b.min.y;
            float len = alongX ? b.size.x : b.size.z;
            const float step = 0.1f;
            float runStart = float.NaN;
            for (float d = -len / 2f; d <= len / 2f + step; d += step)
            {
                bool solid = d <= len / 2f && Physics.Raycast(face + axis * d + inward * 0.5f + Vector3.up * 0.6f, -inward, 0.8f);
                if (solid && float.IsNaN(runStart)) runStart = d;
                if (!solid && !float.IsNaN(runStart))
                {
                    float a = runStart, e = d - step;
                    if (e - a > 0.3f)
                    {
                        var mid = face + axis * ((a + e) / 2f);
                        float runLen = e - a + step;
                        var sizeBand = alongX ? new Vector3(runLen, WallBandHeight, WallBandThick) : new Vector3(WallBandThick, WallBandHeight, runLen);
                        var sizeTrim = alongX ? new Vector3(runLen, WallTrimHeight, WallTrimDepth) : new Vector3(WallTrimDepth, WallTrimHeight, runLen);
                        BandBox(group, $"Band_{r.name}_{pieces}", mid + inward * (WallBandThick / 2f) + Vector3.up * (WallBandHeight / 2f), sizeBand, tile, r);
                        BandBox(group, $"Trim_{r.name}_{pieces}", mid + inward * (WallTrimDepth / 2f) + Vector3.up * (WallBandHeight + WallTrimHeight / 2f), sizeTrim, trim, r);
                        pieces++;
                    }
                    runStart = float.NaN;
                }
            }
        }
        Debug.Log($"[Polish] {rootName} 타일 띠 {pieces}토막");
    }

    static void BandBox(Transform parent, string name, Vector3 center, Vector3 size, Material m, Renderer like)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>()); // 얇은 띠라 걸리지 않게(벽 충돌이 이미 있다)
        go.transform.SetParent(parent, true);
        go.transform.position = center; go.transform.localScale = size;
        go.layer = like.gameObject.layer;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.renderingLayerMask = like.renderingLayerMask; // 방별 빛 레이어를 벽과 같게
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(like.gameObject));
    }

    const string IntroProfilePath = "Assets/Settings/HDRP_GB_Intro_Profile.asset";
    const float IntroAoIntensity = 1.6f, IntroAoRadius = 2f;
    const float IntroContrast = 6f, IntroSaturation = -16f; // 전역 -8 / -22

    /// <summary>회반죽 텍스처 두 장(색, 노멀)을 만든다. 이미 있으면 다시 만든다(값을 바꿔 다시 돌릴 수 있게).</summary>
    static void MakePlasterTextures()
    {
        int n = PlasterSize;
        var height = new float[n * n];
        var albedo = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n;
                float grain = TileFbm(u, v, 48f, 3, 11.3f);          // 고운 모래 알갱이
                float lumps = TileFbm(u, v, 9f, 4, 37.1f);           // 흙손 자국 같은 큰 굴곡
                float mottle = TileFbm(u, v, 2f, 3, 71.9f);          // 아주 큰 얼룩(색 차이)
                height[y * n + x] = grain * 0.45f + lumps * 0.55f;
                // 밝기: 1 근처에서 아주 조금씩 다르게(밝은 벽이 회색으로 더러워 보이지 않게)
                float l = 1f - 0.05f * mottle - 0.035f * grain - 0.02f * lumps;
                // 세로로 흐른 옅은 물때(몇 줄)
                float streak = Mathf.Pow(Mathf.Clamp01(TileFbm(u * 0.25f, v, 1f, 1, 5.5f) * 2f - 1.1f), 2f) * Mathf.PerlinNoise(u * 40f + 3f, 0.5f);
                l -= 0.06f * streak;
                var c = new Color(l, l * 0.995f, l * 0.985f);
                albedo[y * n + x] = c;
            }
        WritePng(PlasterAlbedoPath, albedo, n, true, false);

        var normal = new Color32[n * n];
        const float strength = 6f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float hl = height[y * n + (x - 1 + n) % n], hr = height[y * n + (x + 1) % n];
                float hd = height[((y - 1 + n) % n) * n + x], hu = height[((y + 1) % n) * n + x];
                var nv = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                normal[y * n + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
            }
        WritePng(PlasterNormalPath, normal, n, false, true);
    }

    /// <summary>이음매 없이 반복되는 0~1 잡음(가로세로 모두 1마다 같은 값). 여러 겹 겹친다.</summary>
    static float TileFbm(float u, float v, float freq, int octaves, float seed)
    {
        float sum = 0f, amp = 1f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            float f = freq * (1 << o);
            // 네 귀퉁이 값을 섞어 가장자리를 맞춘다
            float a = Mathf.PerlinNoise(u * f + seed, v * f + seed * 0.7f);
            float b = Mathf.PerlinNoise((u - 1f) * f + seed, v * f + seed * 0.7f);
            float c = Mathf.PerlinNoise(u * f + seed, (v - 1f) * f + seed * 0.7f);
            float d = Mathf.PerlinNoise((u - 1f) * f + seed, (v - 1f) * f + seed * 0.7f);
            float val = Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
            sum += val * amp; norm += amp; amp *= 0.5f;
        }
        return sum / norm;
    }

    static void WritePng(string path, Color32[] px, int n, bool srgb, bool isNormal)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, !srgb);
        tex.SetPixels32(px); tex.Apply(false);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = srgb;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        ti.anisoLevel = 4;
        ti.SaveAndReimport();
    }
}

// 2026-11-30 그래픽 다듬기 2단계(노란 방)는 시도 후 되돌렸다: 반사광 0.03→0.55·노출 7.5·옅은 안개로 밝힌 모습보다
// 원래의 어둡고 무거운 밝기가 낫다는 사용자 결정. 노란 방 볼륨은 원래 값 그대로 둔다.

// 2026-11-30 그래픽 다듬기 3단계: 파란 침실·파란 복도.
// 비교 사진(production/qa/evidence/polish-blue-2026-11-30/before_*)에서 벽·천장이 무늬 없는 단색 파랑이라, 특히 복도가 매끈한 파란 터널(회색 상자)처럼 보였다.
// 노란 방에서 사용자가 "원래 어두운 밝기가 낫다"고 했으므로 빛·노출·안개는 건드리지 않고 표면만: 벽은 세로 줄무늬 벽지, 천장은 회반죽.
// 색은 원래 재질 색(파랑)을 그대로 곱해 쓴다(텍스처는 거의 흰 회색).
public static partial class GreyboxGraphicsPass
{
    const string BlueWallpaperAlbedoPath = "Assets/Textures/Greybox/GB_Blue_Wallpaper_Albedo.png";
    const string BlueWallpaperNormalPath = "Assets/Textures/Greybox/GB_Blue_Wallpaper_Normal.png";
    const string BedroomWallMatPath = "Assets/Materials/Greybox/GB_Bedroom_Wall.mat";
    const float BlueWallpaperTileMeters = 0.8f;   // 줄무늬 8쌍 = 한 쌍 10cm
    const int BlueStripePairs = 8;

    [MenuItem("DEPTH 5m/Polish/Blue Bedroom")]
    public static void ApplyPolishBlueMenu()
    {
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ApplyPolishBlue();
        Debug.Log("[Polish] 파란 침실·복도 다듬기 완료");
    }

    // 사용자 결정(2026-11-30): 침실은 줄무늬·회반죽 천장을 뺀 원래 모습(밝기 포함)이 낫고, 복도 줄무늬만 좋다.
    // 그래서 침실 벽·천장 재질은 원래 그대로 두고, 복도 벽(BlueCorridor/Shell)만 침실 벽을 복사한 새 재질로 바꿔 줄무늬를 입힌다.
    const string BlueCorridorWallMatPath = "Assets/Materials/Greybox/GB_BlueCorridor_Wall.mat";

    static void ApplyPolishBlue()
    {
        MakeBlueWallpaper();
        var bedroomWall = AssetDatabase.LoadAssetAtPath<Material>(BedroomWallMatPath);
        if (bedroomWall == null) { Debug.LogWarning("[Polish] 침실 벽 재질 없음"); return; }

        var wall = AssetDatabase.LoadAssetAtPath<Material>(BlueCorridorWallMatPath);
        if (wall == null) { wall = new Material(bedroomWall); AssetDatabase.CreateAsset(wall, BlueCorridorWallMatPath); }
        wall.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(BlueWallpaperAlbedoPath));
        wall.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(BlueWallpaperNormalPath));
        wall.SetFloat("_NormalScale", 0.6f);
        wall.SetFloat("_UVBase", 5f);
        wall.SetFloat("_TexWorldScale", 1f / BlueWallpaperTileMeters);
        wall.SetFloat("_Smoothness", 0.28f); // 종이 벽지: 살짝 윤기
        ValidateHdMaterial(wall); EditorUtility.SetDirty(wall);
        AssetDatabase.SaveAssets();

        int swapped = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            if (!IsUnder(r.transform, "BlueCorridor")) continue;
            var mats = r.sharedMaterials; bool hit = false;
            for (int i = 0; i < mats.Length; i++) if (mats[i] == bedroomWall) { mats[i] = wall; hit = true; }
            if (hit) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); swapped++; }
        }
        Debug.Log($"[Polish] 복도 벽 줄무늬 재질로 바꿈: {swapped}개");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static bool IsUnder(Transform t, string name)
    {
        for (; t != null; t = t.parent) if (t.name == name) return true;
        return false;
    }

    /// <summary>세로 줄무늬 벽지(색 + 노멀). 넓은 밝은 줄과 좁은 어두운 줄이 번갈고, 밝은 줄 안에 작은 마름모 점, 종이 결, 아주 옅은 얼룩.</summary>
    static void MakeBlueWallpaper()
    {
        int n = PlasterSize;
        var albedo = new Color32[n * n];
        var height = new float[n * n];
        float pair = 1f / BlueStripePairs;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n;
                float pu = Mathf.Repeat(u, pair) / pair;             // 한 쌍 안의 위치 0~1
                bool wide = pu < 0.68f;                               // 넓은 밝은 줄 68%, 좁은 어두운 줄 32%
                float edge = Mathf.Min(Mathf.Abs(pu - 0.68f), Mathf.Min(pu, 1f - pu)) * pair * n; // 줄 경계까지 픽셀
                float l = wide ? 1f : 0.80f;
                if (edge < 1.5f) l -= 0.06f;                          // 경계의 가는 선
                if (wide)
                {
                    // 밝은 줄 가운데 작은 마름모 점(세로 간격 = 한 쌍 폭)
                    float cx = Mathf.Abs(pu - 0.34f) / 0.34f;
                    float cy = Mathf.Abs(Mathf.Repeat(v, pair) / pair - 0.5f) * 2f;
                    if (cx + cy < 0.22f) l -= 0.07f;
                }
                float grain = TileFbm(u, v, 64f, 2, 13.7f);
                float stain = TileFbm(u, v, 3f, 3, 91.3f);
                l += (grain - 0.5f) * 0.05f - Mathf.Clamp01(stain - 0.55f) * 0.18f;
                albedo[y * n + x] = new Color(l, l, l);
                height[y * n + x] = (wide ? 0.6f : 0.4f) + (grain - 0.5f) * 0.3f;
            }
        WritePng(BlueWallpaperAlbedoPath, albedo, n, true, false);

        var normal = new Color32[n * n];
        const float strength = 4f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float hl = height[y * n + (x - 1 + n) % n], hr = height[y * n + (x + 1) % n];
                float hd = height[((y - 1 + n) % n) * n + x], hu = height[((y + 1) % n) * n + x];
                var nv = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                normal[y * n + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
            }
        WritePng(BlueWallpaperNormalPath, normal, n, false, true);
    }
}

// 2026-11-30 그래픽 다듬기 4단계: 하늘 계단.
// 비교 사진(production/qa/evidence/polish-sky-2026-11-30/before_*)에서 계단이 무늬 없는 밝은 회색 상자라 하늘 안개와 섞여 뿌옇고,
// 디딤판 경계가 거의 안 보였다. 하늘 계단은 천사 방과 같은 볼륨 프로필을 써서 전역 대비 -8·채도 -22가 그대로 걸려 있었다.
// 사용자가 원래 밝기를 좋아하므로 노출·빛·안개는 그대로 두고: 계단에 돌 질감, 하늘 계단 전용 프로필에서 대비만 조금 되돌리고 SSAO로 디딤판 사이 그늘.
public static partial class GreyboxGraphicsPass
{
    const string StoneAlbedoPath = "Assets/Textures/Greybox/GB_Stair_Stone_Albedo.png";
    const string StoneNormalPath = "Assets/Textures/Greybox/GB_Stair_Stone_Normal.png";
    const string StairStoneMatPath = "Assets/Materials/Greybox/GB_Stair_Stone.mat";
    const string AngelProfilePath = "Assets/Settings/HDRP_GB_Angel_Profile.asset";
    const string SkyStairsProfilePath = "Assets/Settings/HDRP_GB_SkyStairs_Profile.asset";
    const float StoneTileMeters = 1.2f;
    const float SkyStairsContrast = 8f, SkyStairsSaturation = -12f; // 전역 -8 / -22
    const float SkyStairsAoIntensity = 1.4f, SkyStairsAoRadius = 1.2f;

    [MenuItem("DEPTH 5m/Polish/Sky Stairs")]
    public static void ApplyPolishSkyMenu()
    {
        scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        ApplyPolishSky();
        Debug.Log("[Polish] 하늘 계단 다듬기 완료");
    }

    static void ApplyPolishSky()
    {
        MakeStoneTextures();
        var m = AssetDatabase.LoadAssetAtPath<Material>(StairStoneMatPath);
        if (m != null)
        {
            m.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(StoneAlbedoPath));
            m.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(StoneNormalPath));
            m.SetFloat("_NormalScale", 0.8f);
            m.SetFloat("_UVBase", 5f);
            m.SetFloat("_TexWorldScale", 1f / StoneTileMeters);
            m.SetFloat("_Smoothness", 0.18f);
            ValidateHdMaterial(m); EditorUtility.SetDirty(m);
        }
        else Debug.LogWarning("[Polish] 계단 돌 재질 없음");

        // 하늘 계단 전용 프로필(천사 방 프로필 복사) — 천사 방은 그대로 둔다
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(SkyStairsProfilePath) == null)
            AssetDatabase.CopyAsset(AngelProfilePath, SkyStairsProfilePath);
        var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SkyStairsProfilePath);
        if (!prof.TryGet<ScreenSpaceAmbientOcclusion>(out var ao)) ao = Persist(prof, prof.Add<ScreenSpaceAmbientOcclusion>(false));
        ao.active = true;
        ao.intensity.Override(SkyStairsAoIntensity);
        ao.radius.Override(SkyStairsAoRadius);
        ao.directLightingStrength.Override(0.3f);
        if (!prof.TryGet<ColorAdjustments>(out var ca)) ca = Persist(prof, prof.Add<ColorAdjustments>(false));
        ca.active = true;
        ca.contrast.Override(SkyStairsContrast);
        ca.saturation.Override(SkyStairsSaturation);
        EditorUtility.SetDirty(prof);
        AssetDatabase.SaveAssets();

        var root = GameObject.Find("GB_04b_SkyStairs");
        int set = 0;
        if (root != null)
            foreach (var v in root.GetComponentsInChildren<Volume>(true))
                if (v.sharedProfile != null && AssetDatabase.GetAssetPath(v.sharedProfile) == AngelProfilePath) { v.sharedProfile = prof; EditorUtility.SetDirty(v); set++; }
        Debug.Log($"[Polish] 하늘 계단 볼륨 {set}개에 전용 프로필");
        ApplySkyStairsDepth(root);
        ApplySkyStairsLonger(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>오래된 석회암 돌(색 + 노멀): 큰 얼룩, 고운 알갱이, 작은 구멍 점, 아주 옅은 실금.</summary>
    static void MakeStoneTextures()
    {
        int n = PlasterSize;
        var height = new float[n * n];
        var albedo = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n;
                float mottle = TileFbm(u, v, 3f, 4, 21.7f);
                float grain = TileFbm(u, v, 64f, 2, 53.3f);
                float pitN = TileFbm(u, v, 40f, 2, 88.1f);
                float pit = Mathf.Clamp01((pitN - 0.68f) * 8f);           // 드문드문 작은 구멍
                float vein = 1f - Mathf.Abs(TileFbm(u, v, 5f, 4, 14.2f) * 2f - 1f);
                vein = Mathf.Pow(Mathf.Clamp01((vein - 0.96f) * 25f), 2f); // 가는 실금(드물게)
                height[y * n + x] = grain * 0.35f + mottle * 0.25f - pit * 0.5f - vein * 0.15f;
                // 첫 시도(얼룩 0.12·실금 0.12)는 대리석 얼룩처럼 지저분해 보여 옅게 줄였다
                float l = 1f - 0.05f * mottle - 0.05f * grain - 0.14f * pit - 0.04f * vein;
                albedo[y * n + x] = new Color(l, l * 0.985f, l * 0.955f);
            }
        WritePng(StoneAlbedoPath, albedo, n, true, false);

        var normal = new Color32[n * n];
        const float strength = 5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float hl = height[y * n + (x - 1 + n) % n], hr = height[y * n + (x + 1) % n];
                float hd = height[((y - 1 + n) % n) * n + x], hu = height[((y + 1) % n) * n + x];
                var nv = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                normal[y * n + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
            }
        WritePng(StoneNormalPath, normal, n, false, true);
    }

    // 2026-11-30 사용자 요청: "방에 들어와 계단에 오를 때까지는 똑같은 벽 색, 아래를 내려다봤을 때만 오는 공포감".
    // 처음에는 선반 칸이 발판 바로 아래(-1.5m)부터 시작해, 들어오자마자 먼 벽 아래로 칸칸이 다 보였다.
    // → 선반 통로(Shaft)를 통째로 SkyShaftDrop만큼 내리고, 비는 자리는 하늘 벽(빛 안 받는 같은 색)을 아래로 늘려 채운다.
    //   그 아래는 검은 높이 안개로 점점 어둡게 묻는다.
    // 천사 방 쪽 막힌 벽(Seal_AngelToStairs)은 빛 받는 파란 재질이라 대비를 올린 뒤 하늘색으로 튀었다 → 둘레 벽과 같은 재질.
    const float SkyShaftDrop = 15f;          // 선반 맨 위: -1.5 → -16.5m
    const float SkyShellBottom = -1.5f - SkyShaftDrop;
    // 처음 값(-7/-3/10m)은 벽 끝(-16.5) 근처가 아직 반쯤 밝아, 하늘 벽이 끝나는 자리가 검은 빈 곳과 날카롭게 갈려 깨져 보였다.
    // -3/0m로 올리면 입구에서도 발판 아래 어두운 띠가 보여 -6/-3m로 내렸다(입구 밝기 113.6 → 112.8, 처음과 같음).
    const float SkyFogBase = -6f, SkyFogMax = -3f, SkyFogMeanFreePath = 3f; // 안개 밑면(가장 짙음)·윗면, 밑면 아래 시야 거리
    const string SkyFogName = "Polish_DepthFog"; // 예전 국소 안개 이름(다시 돌리면 지운다)

    static void ApplySkyStairsDepth(GameObject root)
    {
        if (root == null) return;
        var gen = root.transform.Find(GenName);
        var shaft = gen.Find("Shaft");
        shaft.localPosition = new Vector3(0f, -SkyShaftDrop, 0f); // 다시 돌려도 같은 자리(절대값)

        // 하늘 벽을 아래로 늘린다(맨 아래가 -1.5인 판만). 위 끝은 그대로.
        var unlit = AssetDatabase.LoadAssetAtPath<Material>(SkyUnlitMatPath);
        int grown = 0;
        foreach (Transform t in gen.Find("Shell"))
        {
            var b = t.GetComponent<Renderer>().bounds;
            if (Mathf.Abs(b.min.y - (-1.5f)) > 0.05f && Mathf.Abs(b.min.y - SkyShellBottom) > 0.05f) continue;
            float top = b.max.y;
            var lp = t.localPosition; var ls = t.localScale;
            ls.y = top - SkyShellBottom; lp.y = (top + SkyShellBottom) / 2f;   // 부모 위치 y=0이라 월드=로컬 높이
            t.localPosition = lp; t.localScale = ls; grown++;
        }

        // 막힌 벽 → 둘레 하늘 벽과 같은 재질
        int sealed_ = 0;
        var seal = root.transform.Find("Seal_AngelToStairs") ?? FindDeep(root.transform, "Seal_AngelToStairs");
        if (seal != null && unlit != null)
            foreach (var r in seal.GetComponentsInChildren<MeshRenderer>(true))
            { r.sharedMaterial = unlit; r.shadowCastingMode = ShadowCastingMode.Off; EditorUtility.SetDirty(r); sealed_++; }

        // 검은 안개: 하늘 계단 전용 프로필의 높이 안개를 검게. 발판(0m) 아래로 내려갈수록 짙어지고, 발판 위 눈높이에서는 거의 없다.
        // (처음엔 국소 볼륨 안개(반사율 0)를 넣었지만 화면에서 거의 보이지 않아 높이 안개로 바꿨다.)
        var oldFog = gen.Find(SkyFogName);
        if (oldFog != null) Object.DestroyImmediate(oldFog.gameObject);
        var sp = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SkyStairsProfilePath);
        if (sp != null && sp.TryGet<Fog>(out var fog))
        {
            fog.colorMode.Override(FogColorMode.ConstantColor);
            fog.color.Override(Color.black);
            fog.tint.Override(Color.white);
            fog.baseHeight.Override(SkyFogBase);
            fog.maximumHeight.Override(SkyFogMax);
            fog.meanFreePath.Override(SkyFogMeanFreePath);
            fog.enableVolumetricFog.Override(false); // 볼륨 안개는 빛을 흩뿌려 밝아진다 → 끄고 검은 높이 안개만
            EditorUtility.SetDirty(sp);
            AssetDatabase.SaveAssets();
        }
        else Debug.LogWarning("[Polish] 하늘 계단 프로필에 안개 없음");

        // 선반을 내린 만큼 볼륨(색 보정) 범위도 아래로
        foreach (var v in root.GetComponentsInChildren<Volume>(true))
            if (v.TryGetComponent<BoxCollider>(out var bc) && AssetDatabase.GetAssetPath(v.sharedProfile) == SkyStairsProfilePath)
            {
                float yTop = v.transform.position.y + bc.center.y + bc.size.y / 2f, yBot = -80f - SkyShaftDrop;
                bc.size = new Vector3(bc.size.x, yTop - yBot, bc.size.z);
                bc.center = new Vector3(bc.center.x, (yTop + yBot) / 2f - v.transform.position.y, bc.center.z);
                EditorUtility.SetDirty(bc);
            }
        Debug.Log($"[Polish] 선반 {SkyShaftDrop}m 내림, 하늘 벽 {grown}장 늘림, 막힌 벽 {sealed_}개 하늘 재질, 검은 안개");
    }

    static Transform FindDeep(Transform t, string name)
    {
        foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
        return null;
    }

    // 2026-11-30 사용자 요청 "계단 길이가 더 길면 좋겠어" → 고른 방식: "오를 때만 길게"(계단 모양·마지막 수영장 자리는 그대로).
    // 계단 기믹(StairsTreadmill)의 "문을 보며 오르는 동안 방과 플레이어를 함께 뒤로 되돌리기"를 켠다(maxBack).
    // 예전에 0으로 꺼 둔 까닭(되돌리면 선반이 하늘 벽 아래로 내려가 틈이 보임)은 선반을 15m 내리고 검은 안개를 깔아 없어졌다.
    // 되돌린 만큼 계단 위 끝이 비므로 덧칸을 SkyExtraTotal칸까지 늘리고, 함께 내려가는 뒤쪽(북쪽) 벽은 위로 늘려 천장과 틈이 안 생기게 한다.
    const float SkyTreadmillBack = 9f;   // 앞으로 9m(= 30칸) 오르는 동안 문이 가까워지지 않는다. 60칸 → 체감 90칸
    const int SkyExtraTotal = 34;        // 덧칸 총수(원래 18). 9m / 0.3m = 30칸 + 여유
    const float SkyNorthWallTop = 28f;   // 뒤쪽 벽 위 끝(천장 20m). 9m 되돌리면 6m 내려가도 천장보다 높다
    // 뒤쪽 벽 아래 끝 = 선반 맨 위(-16.5). 뒤쪽 벽과 선반은 함께 움직여 둘 사이가 벌어지지 않는다.
    // (한때 -32까지 늘렸더니 북쪽 선반 뒤판과 같은 면에 겹쳐 오르는 동안 깜빡이며 깨져 보였다.)
    const float SkyNorthWallBottom = SkyShellBottom;
    const string SkirtPrefix = "Polish_TreadmillSkirt_";

    static void SetSpanY(Transform t, float? bottom, float? top)
    {
        if (t == null) return;
        var b = t.GetComponent<Renderer>().bounds;
        float y0 = bottom ?? b.min.y, y1 = top ?? b.max.y;
        var lp = t.localPosition; var ls = t.localScale;
        ls.y = y1 - y0; lp.y = (y0 + y1) / 2f;   // 부모 높이 0
        t.localPosition = lp; t.localScale = ls;
    }

    static Transform Skirt(Transform parent, string name, Vector3 center, Vector3 size, Material m, Transform like)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, true);
        go.transform.position = center; go.transform.localScale = size;
        go.layer = like.gameObject.layer;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        var lr = like.GetComponent<MeshRenderer>(); mr.renderingLayerMask = lr.renderingLayerMask;
        return go.transform;
    }

    static void ApplySkyStairsLonger(GameObject root)
    {
        var tm = root.GetComponentInChildren<StairsTreadmill>(true);
        if (tm == null) { Debug.LogWarning("[Polish] 계단 기믹 없음"); return; }
        var stepsGroup = FindDeep(root.transform, "Steps");

        // 덧칸 늘리기: 예전에 늘린 것(StepExtraP_)은 지우고 마지막 원래 덧칸에서 이어 만든다
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r in tm.steps) if (r != null && !r.name.StartsWith("StepExtraP_")) list.Add(r);
        for (int i = stepsGroup.childCount - 1; i >= 0; i--)
            if (stepsGroup.GetChild(i).name.StartsWith("StepExtraP_")) Object.DestroyImmediate(stepsGroup.GetChild(i).gameObject);
        var lastStep = list[list.Count - 1].transform;
        int have = 0; foreach (var r in list) if (r.name.StartsWith("StepExtra_")) have++;
        for (int i = 0; i < SkyExtraTotal - have; i++)
        {
            var go = Object.Instantiate(lastStep.gameObject, stepsGroup);
            go.name = $"StepExtraP_{i:00}";
            go.transform.position = lastStep.position + new Vector3(0f, 0.2f * (i + 1), -0.3f * (i + 1));
            var mr = go.GetComponent<MeshRenderer>(); mr.enabled = false;
            list.Add(mr);
        }
        tm.steps = list.ToArray();
        tm.maxBack = SkyTreadmillBack;
        EditorUtility.SetDirty(tm);

        // 뒤쪽(북쪽) 벽은 기믹과 함께 움직인다: 되돌리면 뒤(+Z)·아래로, 뒤돌아본 순간 옮기면 앞(-Z)·위로.
        // 위·아래로 넉넉히 늘려 어느 쪽으로 옮겨도 천장·검은 안개와 틈이 안 생기게 한다.
        foreach (var n in new[] { "North_W", "North_E", "North_Above" })
            SetSpanY(FindDeep(root.transform, n), null, SkyNorthWallTop);
        foreach (var n in new[] { "North_W", "North_E", "North_Below" })
            SetSpanY(FindDeep(root.transform, n), SkyNorthWallBottom, null);

        // 되돌리면 뒤쪽 벽이 고정된 옆벽·천장 끝(z -144.8)보다 뒤로 가 사이가 뚫린다(꼭대기에서 뒤돌아보면 천사 방 하늘이 보였다).
        // → 뒤쪽 벽과 함께 움직이는 가림판(옆 두 장, 위 한 장)을 방 안쪽으로 겹쳐 둔다. 평소에는 옆벽 바로 바깥·천장 위에 숨어 있고,
        //   되돌리면 같이 뒤로 가서 빈 사이를 같은 하늘색으로 막는다.
        var tmMovers = new System.Collections.Generic.List<Transform>();
        foreach (var m in tm.movers) if (m != null && !m.name.StartsWith(SkirtPrefix)) tmMovers.Add(m);
        var gen = root.transform.Find(GenName);
        for (int i = gen.childCount - 1; i >= 0; i--) if (gen.GetChild(i).name.StartsWith(SkirtPrefix)) Object.DestroyImmediate(gen.GetChild(i).gameObject);
        var west = FindDeep(root.transform, "West");
        var unlit = AssetDatabase.LoadAssetAtPath<Material>(SkyUnlitMatPath);
        const float zN = -144.8f, x0 = 22.15f, x1 = 34.15f, ceilY = 20f, out_ = 0.03f;
        float len = SkyTreadmillBack + 0.6f, drop = SkyTreadmillBack * tm.slope;
        float zc = zN - len / 2f;
        tmMovers.Add(Skirt(gen, SkirtPrefix + "W", new Vector3(x0 - out_, (SkyNorthWallBottom + SkyNorthWallTop) / 2f, zc), new Vector3(0.04f, SkyNorthWallTop - SkyNorthWallBottom, len), unlit, west));
        tmMovers.Add(Skirt(gen, SkirtPrefix + "E", new Vector3(x1 + out_, (SkyNorthWallBottom + SkyNorthWallTop) / 2f, zc), new Vector3(0.04f, SkyNorthWallTop - SkyNorthWallBottom, len), unlit, west));
        tmMovers.Add(Skirt(gen, SkirtPrefix + "Top", new Vector3((x0 + x1) / 2f, ceilY + out_ + drop, zc), new Vector3(x1 - x0 + 0.2f, 0.04f, len), unlit, west));
        tm.movers = tmMovers.ToArray();

        // 뒤쪽 벽이 물러나면 그 사이로 천사 방 출구 통로가 들어와 보인다 → 되돌린 동안 천사 방 렌더러를 숨긴다(기믹이 끄고 켠다)
        var angel = GameObject.Find("GB_04_Angel");
        tm.hideWhileBack = angel != null ? angel.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        Debug.Log($"[Polish] 되돌린 동안 숨길 천사 방 렌더러 {tm.hideWhileBack.Length}개");

        // 이음매: 북·남 벽은 문 둘레를 조각(W·E·Above·Below·막힌 벽)으로 맞대어 놓았다. 꼭대기처럼 먼 곳에서 맞댄 자리가
        // 끊겨 보이지 않게(2026-11-30 사용자 피드백 "깨져 보이는 곳") 가운데 조각을 양옆으로 10cm씩 넓혀 겹치고,
        // 겹친 곳이 깜빡이지 않게 1cm 뒤(방 바깥쪽)로 물린다. 모두 같은 빛 안 받는 색이라 겹쳐도 보이지 않는다.
        const float doorW = 3f, overlap = 0.1f;
        foreach (var (n, z) in new[] { ("North_Above", -144.81f), ("North_Below", -144.81f), ("South_Above", -172.67f), ("South_Below", -172.67f) })
        {
            var t = FindDeep(root.transform, n); if (t == null) continue;
            var lp = t.localPosition; var ls = t.localScale;
            ls.x = doorW + overlap * 2f; lp.z = z;
            t.localPosition = lp; t.localScale = ls;
        }
        // 진짜 점선의 원인: 되돌리면 뒤쪽 벽 모서리(x 22.15/34.15)와 옆 가림판(옆벽 3cm 바깥) 사이에 1cm 틈이 났다.
        // 뒤쪽 벽 양끝을 가림판 바깥까지(15cm) 늘려 모서리를 겹친다.
        foreach (var (n, a, b) in new[] { ("North_W", 22.0f, 26.65f), ("North_E", 29.65f, 34.3f) })
        {
            var t = FindDeep(root.transform, n); if (t == null) continue;
            var ls = t.localScale; ls.x = b - a; t.localScale = ls;
            t.position = new Vector3((a + b) / 2f, t.position.y, t.position.z);
        }
        var plugWall = FindDeep(root.transform, "Seal_AngelToStairs");
        plugWall = plugWall != null ? FindDeep(plugWall, "Wall") : null;
        if (plugWall != null)
        {
            var wp = plugWall.position; wp.z = -144.81f; plugWall.position = wp;
            var ls = plugWall.localScale; ls.x = doorW + overlap * 2f; plugWall.localScale = ls;
        }

        // 마지막 수영장에 들어가 그 문(Seal_StairsToSame)이 닫히면 계단 방을 원래 자리로(엔딩 테이프가 천사 방·계단을 다시 비춘다)
        Transform leave = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "Seal_StairsToSame") { leave = FindDeep(t, "Wall"); break; }
        tm.leaveSeal = leave != null ? leave.gameObject : null;
        tm.leaveZ = -178f; // 그 문 트리거(z -176.9~-173.9)를 지난 뒤
        if (leave == null) Debug.LogWarning("[Polish] 마지막 수영장 문 없음");
        Debug.Log($"[Polish] 계단 기믹 되돌리기 {SkyTreadmillBack}m, 덧칸 {SkyExtraTotal}칸(계단 칸 렌더러 {list.Count}개)");
    }
}
