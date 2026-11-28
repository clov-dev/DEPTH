using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// 물 소리(2026-11-27 사운드 2차 피드백: 물에 들어갔을 때 소리가 나야 한다). 플레이어에 붙인다.
/// 씬의 HDRP 물(WaterSurface, 수영장·수로·가라앉은 도시의 차오르는 물)마다 수면 높이와 넓이를 보고,
/// 발이 수면보다 enterDepth 넘게 잠기면 첨벙 소리를 한 번 내고 <see cref="InWater"/>를 켠다(발소리는 물 헤치는 소리로 바뀐다).
/// 카메라가 수면 아래로 내려가면 귀에 들리는 소리 전체를 먹먹하게(낮은 소리만) 만든다. 샤워실처럼 얕게 고인 물은 들어간 것으로 치지 않는다.
/// </summary>
public class WaterAudio : MonoBehaviour
{
    [Tooltip("발이 수면보다 이만큼(m) 넘게 잠기면 물에 들어간 것이다.")]
    public float enterDepth = 0.25f;
    [Tooltip("첨벙 소리 사이 최소 간격(초).")]
    public float splashCooldown = 1.2f;
    [Tooltip("물에 들어갈 때 첨벙 소리를 낼지. 2026-11-28 사용자 결정: 경박해서 끈다(물 헤치는 발소리·물속 먹먹함은 그대로).")]
    public bool playEnterSplash = false;
    [Tooltip("물속에서 들리는 소리의 위쪽 한계(Hz). 낮을수록 먹먹하다.")]
    public float underwaterCutoff = 900f;
    [Tooltip("수면 아래 이 깊이(m)까지만 물속으로 본다. 더 아래는 다른 층의 방이다(가장 깊은 물 + 여유).")]
    public float maxWaterDepth = 4f;

    /// <summary>지금 물에 들어가 있는지(발이 잠김).</summary>
    public bool InWater { get; private set; }
    /// <summary>지금 카메라가 물속인지.</summary>
    public bool CameraUnderwater { get; private set; }

    WaterSurface[] waters = new WaterSurface[0];
    float[] waterMaxDepth = new float[0]; // 물마다 물속으로 보는 깊이(차오르는 물은 끝없이)
    float lastSplash = -10f;
    AudioLowPassFilter lowPass;

    void Start()
    {
        waters = FindObjectsByType<WaterSurface>(FindObjectsInactive.Include);
        waterMaxDepth = new float[waters.Length];
        // 가라앉은 도시처럼 차오르는 물(FloodRise)은 깊어져도 계속 물속이다
        var floods = FindObjectsByType<FloodRise>(FindObjectsInactive.Include);
        for (int i = 0; i < waters.Length; i++)
        {
            waterMaxDepth[i] = maxWaterDepth;
            if (waters[i] == null) continue;
            foreach (var f in floods)
                if (f != null && (waters[i].transform.IsChildOf(f.transform) || (f.surface != null && (waters[i].transform == f.surface || waters[i].transform.IsChildOf(f.surface) || f.surface.IsChildOf(waters[i].transform)))))
                    waterMaxDepth[i] = float.PositiveInfinity;
        }
    }

    void Update()
    {
        var cam = Camera.main;
        Vector3 foot = transform.position;
        bool inWater = false, camUnder = false;
        for (int i = 0; i < waters.Length; i++)
        {
            var w = waters[i];
            float maxD = i < waterMaxDepth.Length ? waterMaxDepth[i] : maxWaterDepth;
            if (w == null || !w.gameObject.activeInHierarchy) continue; // 먼 방이라 꺼 둔 물(RoomCulling)은 enabled만 꺼지고 그대로 센다
            var t = w.transform;
            float y = t.position.y;
            // 물 판 아래 아주 깊은 곳(다른 층의 방)은 물속이 아니다. 마지막 수영장(수면 11.8m) 아래에 있는 꽃무늬 복도·컴퓨터 방에서
            // 소리가 먹먹해지고 발소리가 젖은 소리로 바뀌었다(2026-11-28 촬영 중 발견).
            if (Inside(t.position, t.lossyScale, t.rotation, foot) && IsSubmerged(y, foot.y, enterDepth, maxD)) inWater = true;
            if (cam != null && Inside(t.position, t.lossyScale, t.rotation, cam.transform.position) && IsSubmerged(y, cam.transform.position.y, 0f, maxD)) camUnder = true;
        }
        if (playEnterSplash && inWater && !InWater && Time.time - lastSplash >= splashCooldown)
        {
            lastSplash = Time.time;
            GameAudio.Play(Cue.WaterEnter, foot);
        }
        InWater = inWater;
        CameraUnderwater = camUnder;
        UpdateMuffle(cam);
    }

    void UpdateMuffle(Camera cam)
    {
        if (lowPass == null)
        {
            if (!camUnderOnce && !CameraUnderwater) return; // 물에 한 번도 안 들어갔으면 필터를 만들지 않는다
            var listener = cam != null ? cam.GetComponent<AudioListener>() : FindAnyObjectByType<AudioListener>();
            if (listener == null) return;
            // ??는 유니티의 '없어진 컴포넌트'를 null로 보지 않아(에디터) 필터 없이 값을 쓰다 오류가 매 프레임 났다 → 명시적으로 확인
            lowPass = listener.GetComponent<AudioLowPassFilter>();
            if (lowPass == null) lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = 22000f;
        }
        camUnderOnce = true;
        float target = CameraUnderwater ? underwaterCutoff : 22000f;
        // 로그 눈금으로 천천히(약 0.3초) 바꿔 뚝 끊기지 않게
        float lf = Mathf.Log(lowPass.cutoffFrequency), lt = Mathf.Log(target);
        lowPass.cutoffFrequency = Mathf.Exp(Mathf.MoveTowards(lf, lt, Time.unscaledDeltaTime * 10f));
    }
    bool camUnderOnce;

    /// <summary>점 p가 물 판(가운데 center, 크기 scale의 x·z, 방향 rot) 위·아래 범위 안인지(높이는 보지 않는다).</summary>
    public static bool Inside(Vector3 center, Vector3 scale, Quaternion rot, Vector3 p)
    {
        Vector3 l = Quaternion.Inverse(rot) * (p - center);
        return Mathf.Abs(l.x) <= Mathf.Abs(scale.x) * 0.5f && Mathf.Abs(l.z) <= Mathf.Abs(scale.z) * 0.5f;
    }

    /// <summary>수면 높이 waterY에서 발 높이 footY까지 잠긴 깊이(음수면 물 위).</summary>
    public static float Depth(float waterY, float footY) => waterY - footY;

    /// <summary>높이 y가 수면 waterY 아래로 minDepth 넘게, maxDepth 이하로 잠겼는지(그보다 깊으면 아래층의 다른 방).</summary>
    public static bool IsSubmerged(float waterY, float y, float minDepth, float maxDepth)
    {
        float d = Depth(waterY, y);
        return d > minDepth && d <= maxDepth;
    }
}
