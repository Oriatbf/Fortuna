using System;
using System.Collections.Generic;
using _Project.Script.Caster;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class AudioManager : Singleton<AudioManager>
{
    private AudioCaster _audioCaster;
    [Tooltip("시작할 때 게임 BGM을 틀지 (타이틀처럼 배경음이 없는 씬은 끔)")]
    [SerializeField] private bool playBgmOnStart = true;
    [Tooltip("시작할 때 틀 BGM (AudioLoader 목록 이름). 타이틀은 MainBGM")]
    [SerializeField] private string bgmName = "BGM";
    
 
    private static readonly List<RaycastResult> _uiHits = new();

    private void Start()
    {
        if (playBgmOnStart) PlayBGM(bgmName);
    }

    // 모든 UI 버튼 클릭에 공통 효과음("UIClick") 재생. 각 버튼에 따로 달지 않고
    // 클릭 시 EventSystem 레이캐스트로 버튼을 감지 → 동적 생성/풀링 버튼까지 모두 포함.
    private void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;

        var es = EventSystem.current;
        if (es == null) return;

        var ped = new PointerEventData(es) { position = Input.mousePosition };
        _uiHits.Clear();
        es.RaycastAll(ped, _uiHits);

        foreach (var hit in _uiHits)
        {
            var btn = hit.gameObject.GetComponentInParent<Button>();
            if (btn != null && btn.interactable && btn.isActiveAndEnabled)
            {
                PlaySFX("UIClick");
                return; // 최상단 버튼 하나만
            }
        }
    }



    public void PlayBGM(string audioName)
    {
        EnsureCaster();
        if (_audioCaster != null) _audioCaster.PlayAudio(audioName);
    }

    // volume이 1보다 크면 겹쳐서 더 크게. 반환값은 중간에 끊고 싶을 때만 씀 (AudioCaster.PlayAudio 참고)
    public AudioSource PlaySFX(string audioName, float pitch = 1f, float volume = 1f)
    {
        EnsureCaster();
        return _audioCaster != null ? _audioCaster.PlayAudio(audioName, pitch, volume) : null;
    }

    public AudioCaster GetAudioCaster()
    {
        EnsureCaster();
        if (_audioCaster == null) Debug.LogError("AudioCaster is null");
        return _audioCaster;
    }

    // 씬 전환 후에도 살아있는 단일 AudioCaster를 재사용 (없으면 1회 생성)
    private void EnsureCaster()
    {
        if (_audioCaster != null) return;

        var obj = UnityEngine.Resources.Load<GameObject>("AudioCaster");
        if (obj == null) { Debug.Log("AudioCaster prefab not found"); return; }
        var go = Object.Instantiate(obj);
        _audioCaster = go.GetComponent<AudioCaster>();
        if (_audioCaster == null) Debug.Log("AudioCaster component not found");
    }
}
