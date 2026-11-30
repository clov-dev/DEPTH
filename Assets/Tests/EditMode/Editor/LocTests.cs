using NUnit.Framework;
using UnityEngine;

/// <summary>한/영 문구 표(Loc): 빠진 번역이 없고, 언어에 맞는 문구를 돌려주며, 처음 언어는 컴퓨터 언어를 따른다.</summary>
public class LocTests
{
    [Test]
    public void EveryKey_HasKoreanAndEnglish()
    {
        // Arrange / Act / Assert
        foreach (var kv in Loc.Table)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(kv.Value.ko), "한국어 빠짐: " + kv.Key);
            Assert.IsFalse(string.IsNullOrWhiteSpace(kv.Value.en), "영어 빠짐: " + kv.Key);
        }
    }

    [Test]
    public void RequestedLanguage_ReturnsThatText()
    {
        // Act
        var ko = Loc.T("hud.objective", Lang.Ko);
        var en = Loc.T("hud.objective", Lang.En);

        // Assert
        Assert.AreEqual("이상현상을 찾아 꿈에서 깨어나세요.", ko);
        Assert.AreEqual("Find the anomalies and wake up from the dream.", en);
    }

    [Test]
    public void UnknownKey_ReturnsKey()
    {
        // Act
        var s = Loc.T("no.such.key", Lang.En);

        // Assert: 빠진 키를 화면에서 바로 알아볼 수 있게 키 그대로
        Assert.AreEqual("no.such.key", s);
    }

    [Test]
    public void DefaultLanguage_FollowsSystemLanguage()
    {
        // Act / Assert
        Assert.AreEqual(Lang.Ko, Loc.DefaultFor(SystemLanguage.Korean));
        Assert.AreEqual(Lang.En, Loc.DefaultFor(SystemLanguage.English));
        Assert.AreEqual(Lang.En, Loc.DefaultFor(SystemLanguage.Japanese));
    }

    [Test]
    public void LanguageNames_MatchEnumOrder()
    {
        // Assert: 설정 행의 선택지 순서 = Lang 값
        Assert.AreEqual(2, Loc.LanguageNames.Length);
        Assert.AreEqual("한국어", Loc.LanguageNames[(int)Lang.Ko]);
        Assert.AreEqual("English", Loc.LanguageNames[(int)Lang.En]);
    }
}
