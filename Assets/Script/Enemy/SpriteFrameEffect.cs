using System.Collections;
using UnityEngine;

// 스프라이트 프레임을 한 번 재생하고 사라지는 효과 (혈관이 끊기는 연출 등)
// 코드에서 만들어 쓰므로 따로 붙일 필요 없음
public class SpriteFrameEffect : MonoBehaviour
{
    public static SpriteRenderer Spawn(Sprite[] frames, float fps, Vector3 position, Quaternion rotation,
                             Vector3 scale, SpriteRenderer copySortingFrom)
    {
        if (frames == null || frames.Length == 0) return null;

        GameObject go = new GameObject("SpriteFrameEffect");
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = scale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        if (copySortingFrom != null)
        {
            sr.sortingLayerID = copySortingFrom.sortingLayerID;
            sr.sortingOrder = copySortingFrom.sortingOrder;
            sr.sharedMaterial = copySortingFrom.sharedMaterial;
        }

        go.AddComponent<SpriteFrameEffect>().StartCoroutine(Play(go, sr, frames, fps));
        return sr; // 정렬 순서 등을 따로 바꾸고 싶을 때
    }

    private static IEnumerator Play(GameObject go, SpriteRenderer sr, Sprite[] frames, float fps)
    {
        float t = 1f / Mathf.Max(1f, fps);
        for (int i = 0; i < frames.Length; i++)
        {
            if (go == null) yield break;
            sr.sprite = frames[i];
            yield return new WaitForSeconds(t);
        }
        if (go != null) Destroy(go);
    }
}