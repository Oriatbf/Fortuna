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

        private void ApplyToMixer(string param, float linear)
        {
            float db = linear == 0f ? -80f : Mathf.Log10(linear) * 20f;
            audioMixer.SetFloat(param, db);
        }

       // public float GetMasterVolume() => _settings.master;
        //public float GetBGMVolume()    => _settings.bgm;
       // public float GetSFXVolume()    => _settings.sfx;

        // pitch: 효과음만 적용 (1이 원래 음)
        public void PlayAudio(string audioName, float pitch = 1f)
        {
            var targetData = _audioDatas.Find(a => a.audioName == audioName);
            if (targetData == null || targetData.clip == null)
            {
                Debug.LogWarning($"[AudioCaster] audio '{audioName}' not found");
                return;
            }

            switch (targetData.audioType)
            {
                case AudioType.BGM:
                    PlayBGM(audioName);
                    break;
                case AudioType.SFX:
                    if (Mathf.Approximately(pitch, 1f)) sfxSource.PlayOneShot(targetData.clip);
                    else PlayPitched(targetData.clip, pitch);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        // 음높이가 다른 효과음은 잠깐 쓰는 AudioSource로 따로 재생 (sfxSource.pitch를 바꾸면 이미 나는 소리까지 바뀜)
        private void PlayPitched(AudioClip clip, float pitch)
        {
            var src = new GameObject("SFX_" + clip.name).AddComponent<AudioSource>();
            src.transform.SetParent(transform, false);
            src.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup; // SFX 볼륨 설정 그대로
            src.volume = sfxSource.volume;
            src.pitch = pitch;
            src.clip = clip;
            src.Play();
            Destroy(src.gameObject, clip.length / pitch + 0.1f);
        }

        // 같은 BGM이 이미 재생 중이면 다시 시작하지 않아 끊기지 않는다
        private void PlayBGM(string audioName)
        {
            var targetData = _audioDatas.Find(a => a.audioName == audioName);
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
           
            ApplyToMixer("BGM", value);
        }

        public void ChangeSFXVolume(float value)
        {
            ApplyToMixer("SFX", value);
        }
    }
    
}