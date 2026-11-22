using System;
using UnityEngine;

public class Chest : MonoBehaviour
{
    private readonly string open = "Open";
    [SerializeField] private float detectRange = 5;                    // 이 거리 안이면 E 안내가 뜨고 열 수 있음
    [SerializeField] private Vector3 promptOffset = new(0f, 1f, 0f);   // E 안내 위치 (상자 기준, 월드 단위)
    [SerializeField] private float promptSize = 0.45f;                 // E 안내 네모 크기
    private bool isOpen = false;

    Animator animator;

    PlayerMovement player;
    private GameObject prompt; // "E" 상호작용 안내

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        animator = GetComponent<Animator>();
        player = FindAnyObjectByType<PlayerMovement>();
        prompt = CreatePrompt(transform, promptOffset, promptSize);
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
        FragmentSpawnManager.Inst.SpawnRandomFragment(transform.position,true);
        prompt.SetActive(false);
        animator.SetTrigger(open);
        Debug.Log("상자가 열렸습니다");
    }

    // 어두운 네모 + 흰 "E" 글자. owner 자식이라 owner가 없어지면 같이 사라짐 (PinballMachine도 씀)
    public static GameObject CreatePrompt(Transform owner, Vector3 promptOffset, float promptSize)
    {
        var root = new GameObject("InteractPrompt");
        root.transform.SetParent(owner, false);
        root.transform.position = owner.position + promptOffset;
        // owner 스케일과 상관없이 같은 크기로 보이게
        Vector3 s = owner.lossyScale;
        root.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f);

        var bg = new GameObject("Background").AddComponent<SpriteRenderer>();
        bg.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f); // 1x1 흰 네모
        bg.color = new Color(0f, 0f, 0f, 0.7f);
        bg.sortingOrder = 100;
        bg.transform.SetParent(root.transform, false);
        bg.transform.localScale = Vector3.one * promptSize;

        var text = EnemyHealth.CreateText("Key", root.transform.position, Color.white);
        text.text = "E";
        text.characterSize = promptSize * 0.12f;
        text.GetComponent<MeshRenderer>().sortingOrder = 101; // 네모 위
        text.transform.SetParent(root.transform, true);

        root.SetActive(false);
        return root;
    }

}
