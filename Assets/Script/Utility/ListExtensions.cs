using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class ListExtensions
{

    public static void Shuffle<T>(this List<T> list)
    {
        int n = 0;
        while (n < list.Count)
        {
            int random = Random.Range(0, list.Count - 1);
            (list[random], list[n]) = (list[n], list[random]);
            n++;
        }
    }
    
    public static void Shuffle<T>(this T[] array)
    {
        for (int i = array.Length - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (array[i], array[j]) = (array[j], array[i]);
        }
    }

    public static List<T> NonDupRandomT<T>(this List<T> list,int count) //중복 없는 랜덤 반환
    {
        HashSet<T> randomHashSet = new HashSet<T>();
        // 서로 다른 값 개수보다 많이 달라고 하면 HashSet이 못 채워서 무한 루프 (빈 목록이면 0개 반환)
        count = Mathf.Min(count, list.Distinct().Count());

        while (randomHashSet.Count < count)
        {
            int random = Random.Range(0, list.Count);
            randomHashSet.Add(list[random]);
        }

        return randomHashSet.ToList();
    }
    
    public static List<T> DupRandomT<T>(this List<T> list,int count)  //중복 있는 랜덤 반환
    {
        List<T> randomList = new List<T>();
        
        while (randomList.Count < count)
        {
            int random = Random.Range(0, list.Count);
            randomList.Add(list[random]);
        }

        return randomList;
    }
}
