using UnityEngine;

namespace Mono
{
    public class MusicController : MonoBehaviour
    {
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip[] audioClips;
    
        private float _baseVolume;

        private void Awake() => _baseVolume = audioSource.volume;

        private void Update()
        {
            audioSource.volume = _baseVolume * GameSettings.MusicVolume;
            
            if (audioClips.Length == 0) return;
            if (audioSource.isPlaying) return;
            audioSource.clip = audioClips[Random.Range(0, audioClips.Length)];
            audioSource.Play();
        }
    }
}