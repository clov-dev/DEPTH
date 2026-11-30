using NUnit.Framework;

/// <summary>
/// 방 순서(RoomRoute)에 목각인형 화실(2026-11-25 추가)이 거실과 침실 사이에 있고,
/// 화실이 들어가기 전에 저장된 이어하기 번호는 한 칸 밀어 읽는다(GameSave).
/// </summary>
public class RoomRouteTests
{
    [Test]
    public void DollRoom_IsBetweenLivingAndBedroom()
    {
        // Arrange
        int doll = System.Array.IndexOf(RoomRoute.RoomNames, "목각인형 화실");

        // Act / Assert
        Assert.AreEqual(RoomRoute.DollRoom, doll, "화실이 방 목록에 없다");
        Assert.AreEqual("밤의 거실", RoomRoute.RoomNames[doll - 1]);
        Assert.AreEqual("파란 침실", RoomRoute.RoomNames[doll + 1]);
        Assert.AreEqual("Spawn_DollRoomArrival", RoomRoute.EntryMarkers[doll]);
    }

    [Test]
    public void OldSave_AtOrAfterDollSlot_ShiftsByOne()
    {
        // Arrange: 화실 전 목록에서 7 = 파란 침실
        const int oldBedroom = 7;

        // Act
        int room = GameSave.MigrateRoom(oldBedroom, 0);

        // Assert
        Assert.AreEqual("파란 침실", RoomRoute.RoomNames[room]);
    }

    [Test]
    public void OldSave_BeforeDollSlot_Unchanged()
    {
        // Act
        int room = GameSave.MigrateRoom(6, 0);

        // Assert
        Assert.AreEqual(6, room);
    }

    [Test]
    public void CurrentSave_Unchanged()
    {
        // Act
        int room = GameSave.MigrateRoom(RoomRoute.DollRoom, GameSave.Version);

        // Assert
        Assert.AreEqual(RoomRoute.DollRoom, room);
    }

    [Test]
    public void NoSave_StaysMinusOne()
    {
        // Act / Assert
        Assert.AreEqual(-1, GameSave.MigrateRoom(-1, 0));
    }
}
