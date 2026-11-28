using NUnit.Framework;

/// <summary>물속 판정(WaterAudio.IsSubmerged). 2026-11-28: 마지막 수영장 수면(11.8m) 아래층의 복도가 '물속'으로 잡혀 소리가 먹먹했다.</summary>
public class WaterAudioTests
{
    const float WaterY = 11.8f;   // 마지막 수영장 수면
    const float MaxDepth = 4f;    // WaterAudio 기본값

    [Test]
    public void IsSubmerged_JustBelowSurface_True()
    {
        // Arrange: 수면 1m 아래
        float y = WaterY - 1f;
        // Act
        bool under = WaterAudio.IsSubmerged(WaterY, y, 0f, MaxDepth);
        // Assert
        Assert.IsTrue(under);
    }

    [Test]
    public void IsSubmerged_RoomOnFloorBelow_False()
    {
        // Arrange: 아래층 복도 카메라 높이(1.6m) — 수면에서 10m 아래
        float y = 1.6f;
        // Act
        bool under = WaterAudio.IsSubmerged(WaterY, y, 0f, MaxDepth);
        // Assert
        Assert.IsFalse(under);
    }

    [Test]
    public void IsSubmerged_AboveSurface_False()
    {
        // Arrange
        float y = WaterY + 0.5f;
        // Act
        bool under = WaterAudio.IsSubmerged(WaterY, y, 0f, MaxDepth);
        // Assert
        Assert.IsFalse(under);
    }

    [Test]
    public void IsSubmerged_FeetShallowerThanEnterDepth_False()
    {
        // Arrange: 발이 0.1m만 잠김(들어간 것으로 치는 깊이 0.25m보다 얕다)
        float y = 0.0f;
        // Act
        bool under = WaterAudio.IsSubmerged(0.1f, y, 0.25f, MaxDepth);
        // Assert
        Assert.IsFalse(under);
    }
}
