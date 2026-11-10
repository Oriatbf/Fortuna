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

        public void PlayAudio(string audioName)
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
                    sfxSource.PlayOneShot(targetData.clip);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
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