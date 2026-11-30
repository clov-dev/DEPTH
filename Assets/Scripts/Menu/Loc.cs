using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>게임 글자 언어.</summary>
public enum Lang { Ko = 0, En = 1 }

/// <summary>
/// 한국어/영어 문구(2026-11-30 사용자 요청: itch.io 이용자 중 영어권이 많아 설정에서 언어를 바꾼다).
/// 메뉴·설정·목표 안내 같은 화면 글자는 모두 <see cref="T"/>로 가져온다. 언어는 PlayerPrefs "set.lang"에 저장하고,
/// 처음에는 컴퓨터 언어가 한국어면 한국어, 아니면 영어로 시작한다. 바꾸면 <see cref="Changed"/>로 알려 메뉴를 다시 그린다.
/// 자막("Where... am I?", "It was all a dream...?")은 목소리가 영어라 두 언어 모두 영어 그대로 둔다.
/// </summary>
public static class Loc
{
    const string PrefKey = "set.lang";

    /// <summary>문구 표. 키 → (한국어, 영어).</summary>
    public static readonly Dictionary<string, (string ko, string en)> Table = new Dictionary<string, (string ko, string en)>
    {
        // 메인 메뉴
        { "menu.start", ("시작하기", "Start") },
        { "menu.continue", ("이어하기", "Continue") },
        { "menu.settings", ("설정", "Settings") },
        { "menu.quit", ("종료하기", "Quit") },
        // 일시정지
        { "pause.resume", ("계속하기", "Resume") },
        { "pause.save", ("저장하기", "Save") },
        { "pause.toMain", ("메인으로 나가기", "Main Menu") },
        { "pause.saved", ("저장했습니다", "Saved") },
        // 설정
        { "set.language", ("언어", "Language") },
        { "set.screenMode", ("화면 모드", "Display Mode") },
        { "set.resolution", ("해상도", "Resolution") },
        { "set.frameRate", ("프레임 제한", "Frame Rate Limit") },
        { "set.motionBlur", ("모션 블러", "Motion Blur") },
        { "set.dlss", ("DLSS", "DLSS") },
        { "set.volume", ("음량", "Volume") },
        { "set.brightness", ("밝기", "Brightness") },
        { "set.sensitivity", ("마우스 감도", "Mouse Sensitivity") },
        { "set.apply", ("적용하기", "Apply") },
        { "opt.fullscreen", ("전체 화면", "Fullscreen") },
        { "opt.windowed", ("창 모드", "Windowed") },
        { "opt.borderless", ("테두리 없음", "Borderless") },
        { "opt.unlimited", ("제한 없음", "Unlimited") },
        { "opt.off", ("끔", "Off") },
        { "opt.on", ("켬", "On") },
        { "opt.unsupported", ("지원 안 됨", "Not supported") },
        // 게임 안
        { "hud.objective", ("이상현상을 찾아 꿈에서 깨어나세요.", "Find the anomalies and wake up from the dream.") },
    };

    /// <summary>언어 선택지에 보이는 이름(그 언어로 쓴다).</summary>
    public static readonly string[] LanguageNames = { "한국어", "English" };

    static Lang? current;

    /// <summary>언어가 바뀌면 불린다(메뉴를 다시 그린다).</summary>
    public static event Action Changed;

    /// <summary>지금 언어.</summary>
    public static Lang Current
    {
        get
        {
            if (current == null) current = (Lang)PlayerPrefs.GetInt(PrefKey, (int)DefaultFor(Application.systemLanguage));
            return current.Value;
        }
    }

    /// <summary>컴퓨터 언어에 따른 처음 언어: 한국어면 한국어, 그 밖은 영어.</summary>
    public static Lang DefaultFor(SystemLanguage system) => system == SystemLanguage.Korean ? Lang.Ko : Lang.En;

    /// <summary>언어를 바꾸고 저장한다. 실제로 바뀌었을 때만 <see cref="Changed"/>를 부른다.</summary>
    public static void Set(Lang lang)
    {
        if (current == lang) return;
        current = lang;
        PlayerPrefs.SetInt(PrefKey, (int)lang);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    /// <summary>키의 지금 언어 문구. 없는 키면 키 그대로(빠진 걸 눈으로 찾게).</summary>
    public static string T(string key) => T(key, Current);

    /// <summary>키의 정한 언어 문구.</summary>
    public static string T(string key, Lang lang) => Table.TryGetValue(key, out var v) ? (lang == Lang.En ? v.en : v.ko) : key;

    // 도메인을 다시 불러오지 않는 Play에서 지난 값·구독이 남지 않게
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { current = null; Changed = null; }
}
