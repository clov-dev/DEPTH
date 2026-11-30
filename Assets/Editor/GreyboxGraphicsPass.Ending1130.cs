using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 2026-11-30 사용자: 엔딩 비디오테이프에 마지막에 추가한 목각인형 화실이 없다 → 방 순서대로(거실 → 화실 → 침실) 넣는다.
// 엔딩 전체(ApplyHiddenEnding)를 다시 짓지 않고, 이미 있는 장면 목록에 화실 장면 하나만 끼워 넣는다. Apply Sound에서 부른다.
public static partial class GreyboxGraphicsPass
{
    const string DollShotName = "Shot_07b_DollRoom";
    const string DollShotAfter = "Shot_07_Living";

    // 들어온 자리(남쪽 문 앞)에서 북쪽 출구 쪽 방 안을 본다: 흰 천 덮은 가구·이젤·인형들이 한눈에.
    static Vector3 DollShotEye => new Vector3(DrCx, 1.6f, DrZ0 + 1.2f);
    static Vector3 DollShotLook => new Vector3(DrCx, 1.0f, DrZ1 - 3f);

    static void ApplyEndingDollShot()
    {
        var he = Object.FindAnyObjectByType<HiddenEnding>(FindObjectsInactive.Include);
        if (he == null || he.montageShots == null || he.montageShots.Length == 0) { Debug.LogWarning("[1130] 엔딩 장면 목록 없음"); return; }

        var list = new List<Transform>(he.montageShots);
        list.RemoveAll(t => t == null);
        int after = list.FindIndex(t => t.name == DollShotAfter);
        if (after < 0) { Debug.LogWarning("[1130] 거실 장면 못 찾음: " + DollShotAfter); return; }

        var shot = list.Find(t => t.name == DollShotName);
        if (shot == null)
        {
            shot = new GameObject(DollShotName).transform;
            shot.SetParent(list[after].parent, true);
        }
        shot.SetPositionAndRotation(DollShotEye, Quaternion.LookRotation(DollShotLook - DollShotEye));
        shot.SetSiblingIndex(list[after].GetSiblingIndex() + 1);

        list.Remove(shot);
        list.Insert(list.FindIndex(t => t.name == DollShotAfter) + 1, shot);
        he.montageShots = list.ToArray();
        EditorUtility.SetDirty(he);
    }
}
