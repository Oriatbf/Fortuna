using System;
using System.Collections;
using System.Collections.Generic;
using _Project.Resources.Loader;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace _Project.Script.Caster
{
    
    public class AudioCaster : MonoBehaviour
    {

        [SerializeField] private AudioSource bgmSource,sfxSource;
        [SerializeField] private AudioMixer audioMixer;
        private const string BgmVolumeKey = "Volume_BGM", SfxVolumeKey = "Volume_SFX"; // PlayerPrefs (0~1)
        public float BGMVolume => PlayerPrefs.GetFloat(BgmVolumeKey, 1f);
        public float SFXVolume => PlayerPrefs.GetFloat(SfxVolumeKey, 1f);

        AudioLoader _audioLoader;
        List<AudioLoader.AudioData> _audioDatas = new List<AudioLoader.AudioData>();


        private  void Awake()
        {

            _audioLoader = UnityEngine.Resources.Load<AudioLoader>("Loader/AudioLoader");
            if (_audioLoader == null)
            {
                Debug.Log("AudioLoader is null");
                return;
            }
            _audioDatas = _audioLoader.AudioDatas;
            if(_audioDatas==null)Debug.LogError("AudioDatas is null");

          //  _settings = AudioSettingsStore.Load(); // JSON에서 볼륨 수치 로드
           // StartCoroutine(LoadVolumesNextFrame());
        }

        /*
        private IEnumerator LoadVolumesNextFrame()
        {
            yield return null; // AudioMixer가 완전히 초기화될 때까지 1프레임 대기
            ApplyToMixer("Master", _settings.master);
            ApplyToMixer("BGM",    _settings.bgm);
            ApplyToMixer("SFX",    _settings.sfx);
        }
        */

        private IEnumerator Start()
        {
            yield return null; // AudioMixer가 완전히 초기화될 때까지 1프레임 대기
            ApplyToMixer("BGM", BGMVolume);
            ApplyToMixer("SFX", SFXVolume);
        }

        private void ApplyToMixer(string param, float linear)
        {
            float db = linear == 0f ? -80f : Mathf.Log10(linear) * 20f;
            audioMixer.SetFloat(param, db);
        }

       // public float GetMasterVolume() => _settings.master;
        //public float GetBGMVolume()    => _settings.bgm;
       // public float GetSFXVolume()    => _settings.sfx;

        // pitch, volume: 효과음만 적용 (1이 원래). volume이 1보다 크면 같은 소리를 겹쳐 더 크게 (AudioSource 볼륨은 1이 최대)
        // 반환: 음 높이나 볼륨을 바꿔서 따로 만든 재생기 (중간에 끊으려면 Destroy). 기본값으로 재생하면 null
        public AudioSource PlayAudio(string audioName, float pitch = 1f, float volume = 1f)
        {
            var targetData = FindData(audioName);
            if (targetData == null || targetData.clip == null)
            {
                Debug.LogWarning($"[AudioCaster] audio '{audioName}' not found");
                return null;
            }

            switch (targetData.audioType)
            {
                case AudioType.BGM:
                    PlayBGM(audioName);
                    return null;
                case AudioType.SFX:
                    if (Mathf.Approximately(pitch, 1f) && Mathf.Approximately(volume, 1f))
                    {
                        sfxSource.PlayOneShot(targetData.clip);
                        return null;
                    }
                    AudioSource last = null;
                    for (float left = volume; left > 0.001f; left -= 1f)
                        last = PlayTemp(targetData.clip, pitch, Mathf.Min(1f, left));
                    return last;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        // 이름으로 클립 찾기 (길이가 필요할 때: 보스 소환 기 모으기 소리를 예고 시간에 맞춰 늘이기 등)
        public AudioClip GetClip(string audioName) => FindData(audioName)?.clip;

        // 직접 만든 AudioSource(반복 소리 등)도 효과음 볼륨 설정을 따르게 할 때 씀
        public AudioMixerGroup SfxGroup => sfxSource != null ? sfxSource.outputAudioMixerGroup : null;

        // 이름의 대소문자가 달라도 찾음 (UIClick / UICLick)
        private AudioLoader.AudioData FindData(string audioName) =>
            _audioDatas.Find(a => string.Equals(a.audioName, audioName, StringComparison.OrdinalIgnoreCase));

        // 음높이/볼륨이 다른 효과음은 잠깐 쓰는 AudioSource로 따로 재생 (sfxSource.pitch를 바꾸면 이미 나는 소리까지 바뀜)
        private AudioSource PlayTemp(AudioClip clip, float pitch, float volume)
        {
            var src = new GameObject("SFX_" + clip.name).AddComponent<AudioSource>();
            src.transform.SetParent(transform, false);
            src.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup; // SFX 볼륨 설정 그대로
            src.volume = sfxSource.volume * volume;
            src.pitch = pitch;
            src.clip = clip;
            src.Play();
            Destroy(src.gameObject, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
            return src;
        }

        // 같은 BGM이 이미 재생 중이면 다시 시작하지 않아 끊기지 않는다
        private void PlayBGM(string audioName)
        {
            var targetData = FindData(audioName);
            if (targetData == null || targetData.clip == null)
            {
                Debug.LogWarning($"[AudioCaster] BGM '{audioName}' not found");
                return;
            }

            if (bgmSource.clip == targetData.clip && bgmSource.isPlaying) return;

            bgmSource.clip = targetData.clip;
            bgmSource.loop = true;
            bgmSource.Play();
        }

        private void Update()
        {

          
            
        }

        public void ChangeMasterVolume(float value)
        {
         
            ApplyToMixer("Master", value);
        }

        public void ChangeBGMVolume(float value)
        {
           
            PlayerPrefs.SetFloat(BgmVolumeKey, value);
            ApplyToMixer("BGM", value);
        }

        public void ChangeSFXVolume(float value)
        {
            PlayerPrefs.SetFloat(SfxVolumeKey, value);
            ApplyToMixer("SFX", value);
        }
    }
    
}