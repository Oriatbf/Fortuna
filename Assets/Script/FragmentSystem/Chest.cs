using System;
using DG.Tweening;
using UnityEngine;

// 2D 상자: Animator의 Open 트리거로 열린 그림. 3D 상자(Prefabs/3D/상자): 자식 Lid가 뒤쪽 경첩을 축으로 열림

public class Chest : MonoBehaviour
{
    private readonly string open = "Open";
    [SerializeField] private float detectRange = 5;                    // 이 거리 안이면 E 안내가 뜨고 열 수 있음
    [SerializeField] private Vector3 promptOffset = new(0f, 1f, 0f);   // E 안내 위치 (상자 기준, 월드 단위)
    [SerializeField] private float promptSize = 0.45f;                 // E 안내 네모 크기
    [SerializeField] private float lidOpenAngle = 105f;                 // 3D: 뚜껑이 열리는 각도
    private bool isOpen = false;
    private Transform lid; // 3D 상자의 뚜껑 (없으면 2D)
    [NonSerialized] public FragmentData fixedFragment; // 정해 두면 무작위 대신 이 조각이 나옴 (튜토리얼). 풀에서 다시 꺼내면 비워짐

    Animator animator;

    PlayerMovement player;
    private GameObject prompt; // "E" 상호작용 안내

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        animator = GetComponent<Animator>();
        lid = transform.Find("Lid");
        player = FindAnyObjectByType<PlayerMovement>();
        prompt = CreatePrompt(transform, promptOffset, promptSize);
        if (lid != null) prompt.transform.rotation = Quaternion.Euler(60f, 0f, 0f); // 3D: 카메라 쪽으로 기울여 납작하지 않게
    }

    // 풀에서 다시 꺼내면 닫힌 상자로
    private void OnEnable()
    {
        isOpen = false;
        fixedFragment = null;
        if (lid != null) { lid.DOKill(); lid.localRotation = Quaternion.identity; }
    }

    private void Update()
    {
        DetectPlayer();
    }

    private void DetectPlayer()
    {
        bool near = !isOpen && player != null
                    && Vector3.Distance(player.transform.position, transform.position) <= detectRange;
        prompt.SetActive(near); // 가까이 있고 아직 안 열었을 때만 보임

        if (near && !SettingUI.IsOpen && Input.GetKeyDown(KeyCode.E))
            OpenChest();
    }

    private void OpenChest()
    {
        isOpen = true;
        AudioManager.Inst.PlaySFX("ChestOpen");
        // 3D면 상자 안(위)에서 튀어나옴
        Vector3 at = lid != null ? transform.position + Vector3.up * 0.8f : transform.position;
        if (fixedFragment != null) FragmentSpawnManager.Inst.SpawnFragment(fixedFragment, at, true);
        else FragmentSpawnManager.Inst.SpawnRandomFragment(at, true);
        prompt.SetActive(false);
        if (animator != null) animator.SetTrigger(open);
        if (lid != null) lid.DOLocalRotate(new Vector3(lidOpenAngle, 0f, 0f), 0.35f).SetEase(Ease.OutBack).SetLink(gameObject);
        Debug.Log("상자가 열렸습니다");
    }

    // 어두운 네모 + 흰 "E" 글자. owner 자식이라 owner가 없어지면 같이 사라짐
    public static GameObject CreatePrompt(Transform owner, Vector3 promptOffset, float promptSize)
    {
        var root = new GameObject("InteractPrompt");
        root.transform.SetParent(owner, false);
        root.transform.position = owner.position + promptOffset;
        // owner 스케일과 상관없이 같은 크기로 보이게
        Vector3 s = owner.lossyScale;
        root.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f);

        var bg = new GameObject("Background").AddComponent<SpriteRenderer>();
        UITheme.MakePanel(bg, Color.white); // 열쇠 모양 작은 패널
        bg.sortingOrder = 100;
        bg.transform.SetParent(root.transform, false);
        bg.size = Vector2.one * promptSize;

        var text = EnemyHealth.CreateText("Key", root.transform.position, UITheme.Gold);
        text.text = "E";
        text.characterSize = promptSize * 0.12f;
        text.GetComponent<MeshRenderer>().sortingOrder = 101; // 네모 위
        text.transform.SetParent(root.transform, true);

        root.SetActive(false);
        return root;
    }

}
