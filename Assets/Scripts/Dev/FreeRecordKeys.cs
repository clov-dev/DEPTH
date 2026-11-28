#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 개발용(에디터에서만): 발표 영상 "직접 녹화"의 키를 게임 프레임 안에서 읽어 알린다(2026-11-28).
/// 편집기 쪽(PresentationFreeRecorder)이 EditorApplication.update에서 키를 읽으면 게임 프레임과 어긋나 눌림을 놓쳤다.
/// P(또는 Home) = 녹화 시작/멈춤, O(또는 End) = 스포 방지 켜기/끄기. 빌드에는 들어가지 않는다.
/// </summary>
public class FreeRecordKeys : MonoBehaviour
{
    /// <summary>녹화 시작/멈춤 키를 눌렀다.</summary>
    public static event System.Action ToggleRecord;
    /// <summary>스포 방지 키를 눌렀다.</summary>
    public static event System.Action ToggleSafe;

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.pKey.wasPressedThisFrame || kb.homeKey.wasPressedThisFrame) ToggleRecord?.Invoke();
        if (kb.oKey.wasPressedThisFrame || kb.endKey.wasPressedThisFrame) ToggleSafe?.Invoke();
    }
}
#endif
